using MassTransit;
using Itm.Shared.Events;

using Microsoft.AspNetCore.Diagnostics.HealthChecks; // Nuevo import para health checks
using Microsoft.Extensions.Diagnostics.HealthChecks; // Nuevo import para health checks
using System.Text.Json; // Nuevo import para serializar la respuesta de health checks en formato JSON

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();

// Configuración del productor de eventos con MassTransit y RabbitMQ
builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("amqps://grzmjtps:iXEPXlLOinIf16Cnx-3vTa7l0nS0es2-@campbell.lmq.cloudamqp.com/grzmjtps");
    });
});

builder.Services.AddHttpClient("InventoryClient", client =>
{
    client.BaseAddress = new Uri("http://localhost:5299");
    client.Timeout = TimeSpan.FromSeconds(5);
}).AddStandardResilienceHandler();

// 1. Registramos el servicio de salud avanzada (Health Checks)

// Le pasamos la URL exacta de CloudAMQP para que el Health Check pueda verificar la conectividad con RabbitMQ. Esto es importante porque si el microservicio no puede conectarse a RabbitMQ, no podrá publicar eventos, lo que afectaría la funcionalidad del sistema.
// Usamos la misma URL que se usa en la configuración de MassTransit para asegurarnos de que el Health Check esté verificando la conectividad con el mismo servidor de RabbitMQ que el microservicio está utilizando para publicar eventos.

string rabbitUrl = "amqps://grzmjtps:iXEPXlLOinIf16Cnx-3vTa7l0nS0es2-@campbell.lmq.cloudamqp.com/grzmjtps";

builder.Services.AddHealthChecks()
    .AddRabbitMQ(rabbitConnectionString: rabbitUrl, name: "CloudAMQP-Broker");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapPost("/api/orders", async (CreateOrderDto order, IHttpClientFactory httpCientFactory, IPublishEndpoint publisher, HttpContext httpContext, ILogger<Program> logger) =>
{
    // Extraemos el pasaporte, el Correlation ID, de los headers de la petición para poder incluirlo en los logs
    var correlationId = httpContext.Request.Headers["X-Correlation-ID"].FirstOrDefault() ?? "SIN-ID";

    // Usamos ILogger con BeginScope para sellar TODOS los logs de este bloque
    using (logger.BeginScope(new Dictionary<string, object> {["CorrelationId"] = correlationId})){
        logger.LogInformation("Iniciando proceso de creación de pedido para ProductId {ProductId} con CorrelationId {CorrelationId}", order.ProductId, correlationId);
    };

    var inventoryClient = httpCientFactory.CreateClient("InventoryClient");

    var reserveResponse = await inventoryClient.PostAsJsonAsync("/api/inventory/reserve", order);

    if (!reserveResponse.IsSuccessStatusCode)
    {
        return Results.Problem($"Failed to reserve inventory for ProductId {order.ProductId}. Status Code: {reserveResponse.StatusCode}");
    }

    try
    {
        bool paymentSuccess = new Random().Next(0, 10) > 5;

        if (!paymentSuccess) throw new Exception("Payment processing failed");

        var reserveContent = await reserveResponse.Content.ReadFromJsonAsync<InventoryReserveOrReleaseResponse>();

        // Lo siguiente hace: 
        // 1. Creamos un nuevo ID para el pedido (En un caso real esto vendría del proceso de creación del pedido en la base de datos)
        // 2. Simulamos un monto total para el pedido (En un caso real esto vendría del microservicio de precios, que a su vez obtiene los precios de una base de datos o de otro servicio)
        // 3. Creamos el evento OrderCreatedEvent con toda la información relevante del pedido
        // 4. Publicamos el evento para que otros microservicios interesados (como el de notificaciones o el de análisis) puedan reaccionar a la creación del pedido
        // En un caso real, el proceso de creación del pedido sería más complejo e involucraría varios pasos adicionales, como validar el pedido, calcular el total, aplicar descuentos, etc. Aquí lo simplificamos para enfocarnos en la parte de eventos y comunicación entre microservicios.
        var newOrderId = Guid.NewGuid();
        decimal simulatedTotalAmount = 150000m; // Simulamos un monto total para el pedido, en el caso real esto viene del microservicio de precios
        var eventMessage = new OrderCreatedEvent(
            OrderId: newOrderId,
            ProductId: order.ProductId,
            CustomerEmail: "test@example.com", // Esto está simulado, en un caso real vendría del token de autenticación o del proceso de checkout
            TotalAmount: simulatedTotalAmount  
        );

        await publisher.Publish(eventMessage);
        Console.WriteLine($"Published OrderCreatedEvent for OrderId: {newOrderId}, ProductId: {order.ProductId}");

        return Results.Ok(new
        {
            Message = "Order created successfully",
            OrderId = newOrderId,
            InventoryReservation = reserveContent,
            CorrelationId = correlationId
        });

    } catch (Exception ex)
    {
        var releaseResponse = await inventoryClient.PostAsJsonAsync("/api/inventory/release", order);
        if (!releaseResponse.IsSuccessStatusCode)
        {
            // Aquí podríamos agregar lógica adicional para manejar el caso en que la liberación del inventario falle, como reintentos o alertas.
            return Results.Problem($"Payment failed and also failed to release inventory for ProductId {order.ProductId}. Status Code: {releaseResponse.StatusCode}");
        }

        var releaseContent = await releaseResponse.Content.ReadFromJsonAsync<InventoryReserveOrReleaseResponse>();

        return Results.Ok(new
        {
            Message = "Payment failed, inventory released successfully",
            OrderId = order.ProductId,
            InventoryRelease = releaseContent,
            CorrelationId = correlationId
        });
    }

}).WithName("CreateOrder");

// 2. Exponemos el endpoint con detalles JSON (Esto es lo nuevo, no solo miramos el liveness sino también el readiness del microservicio, es decir, si el microservicio está listo para recibir tráfico, lo que incluye verificar la conectividad con RabbitMQ). Esto es especialmente útil en entornos de producción y orquestadores como Kubernetes para gestionar el ciclo de vida de los contenedores y asegurarse de que solo se envíe tráfico a instancias saludables del microservicio.
// Mapeamos las rutas y sobreescribimos la respuesta por defecto para entregar un JSON estructurado con detalles para que no solo diga healthy
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";

        var result = JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(), // Wealthy, Unhealthy, Degraded
            checks = report.Entries.Select(entry => new
            {
                Componente = entry.Key,
                Estado = entry.Value.Status.ToString(),
                Descripcion = entry.Value.Description
            })
        });

        await context.Response.WriteAsync(result);
    }
});

// Este comentario se agregó para validar si el ci/cd está funcionando con GitHub Actions cuando detecta que se hicieron cambios en este microservicio
// Este comentario se hizo para un segundo test del ci/cd automation

app.Run();

record CreateOrderDto(int ProductId, int Quantity);
record InventoryReserveOrReleaseResponse(int ProductId, int ReleaseOrReservedQuantity, int RemainingStock, string Message);

