using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using HealthChecks.UI.Client;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var inventoryServiceUrl = builder.Configuration["ServiceUrls:InventoryService"] ?? throw new InvalidOperationException("InventoryServiceUrl is not configured");
var priceServiceUrl = builder.Configuration["ServiceUrls:PriceService"] ?? throw new InvalidOperationException("PriceServiceUrl is not configured");

// Registro de un cliente HTTP
builder.Services.AddHttpClient("InventoryClient", client =>
{
   client.BaseAddress = new Uri(inventoryServiceUrl);
   client.Timeout = TimeSpan.FromSeconds(5); // Si pasan 5 segundos, luego de hacer una petición, y el microservicio aún no responde, entonces no seguimos esperando indefinidamente
}).AddStandardResilienceHandler(); // Esto agrega de forma automática 3 reintentos y un circuit breaker por si falla mucho ya no intenta mas, para no saturar.

builder.Services.AddHttpClient("PriceClient", client =>
{
    client.BaseAddress = new Uri(priceServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(8);
}).AddStandardResilienceHandler();

// REGISTRO DE ARQUITECTURA: CACHÉ DISTRIBUIDA
// Aquí estamos registrando un servicio de caché distribuida usando Redis. Esto nos permite almacenar
// datos en caché que pueden ser compartidos entre diferentes instancias de nuestra aplicación, lo que es especialmente útil en un entorno de microservicios donde podríamos tener múltiples instancias de este BFF corriendo detrás de un balanceador de carga. Al usar una caché distribuida, podemos mejorar el rendimiento y reducir la carga en los servicios backend al almacenar temporalmente los resultados de las peticiones frecuentes.
builder.Services.AddStackExchangeRedisCache(options =>
{
    // En producción (Azure/AWS/GCP), esto viene del appsettings.json o de las variables de entorno, y suele ser una cadena de conexión que incluye la URL del servidor Redis y las credenciales de acceso.
    // Apuntamos al puerto donde levantamos nuestro contenedor de Redis (docker run -p 6379:6379 redis), y le damos un nombre a la instancia de caché para identificarla en los logs y en el dashboard de monitoreo de Redis.
    options.Configuration = "localhost:6379"; // Ajustar si Redis no está en localhost
    options.InstanceName = "ItmTickets_"; // Prefijo para las claves de caché, útil para organizar y evitar colisiones de claves en Redis
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapGet("/api/products/{id}/check-stock", async (int id, IHttpClientFactory httpClientFactory) =>
{
    var client = httpClientFactory.CreateClient("InventoryClient");

    try
    {
        // LLamada sincrona al microservicio de inventario
        var response = await client.GetFromJsonAsync<InventoryItemResponse>($"/api/inventory/{id}");
        if (response is null)
        {
            return Results.NotFound(new { ProductId = id, Message = "Product not found" } );
        }

        return Results.Ok(new { ProductId = id, InventoryData = response, Message = "Verified stock" } );
    } catch (HttpRequestException ex)
    {
        return Results.Problem($"Something went wrong with the Inventory service: {ex.Message}");
    } catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
    {
        return Results.Problem($"Inventory service request time out: {ex.Message}");
    }
})
.WithName("CheckProductStock")
.WithOpenApi();

// PATRÓN CACHE-ASIDE Endpoint que primero consulta la caché antes de hacer la llamada al microservicio. 
// Si la información no está en caché, entonces hace la llamada al microservicio, obtiene la información, la almacena en caché y luego la devuelve al cliente.

app.MapGet("/api/products/{id}", async (int id, IHttpClientFactory httpClientFactory, IDistributedCache cache, ILogger<Program> logger) =>
{
    // 1. Definimos la llave con la que vamos a buscar en redis.
    string cacheKey = $"product_summary_{id}";

    // 2. Cache Ahead: Preguntamos primero a Redis si tenemos la información en caché. Si la tenemos, la devolvemos directamente sin hacer la llamada al microservicio.
    var cachedData = await cache.GetStringAsync(cacheKey);

    if (!string.IsNullOrEmpty(cachedData))
    {
        logger.LogInformation($"Cache hit for product {id}, devolviendo datos desde Redis o memoria ram");
        var resultFromCache = JsonSerializer.Deserialize<object>(cachedData);
        return Results.Ok(resultFromCache);
    }

    logger.LogWarning($"Cache miss for product {id}, haciendo llamada al microservicio (que consume la base de datos) para obtener datos");

    // 3. La red lenta: Si llegamos aquí, es porque no teniamos datos en caché, entonces hacemos la llamada al microservicio para obtener la información.
    var client = httpClientFactory.CreateClient("PriceClient");

    try
    {
        var priceResponse = await client.GetFromJsonAsync<PriceItemResponse>($"/api/prices/{id}");

        var finalProduct = new
        {
            Id = id,
            Name = "Entrada VIP",
            PriceData = priceResponse
        };

        // 4. Guardar en caché para el próximo cliente que pregunte por el mismo producto.
        // Nunca guardar en caché sin venicimiento

        var cacheEntryOptions = new DistributedCacheEntryOptions
        {
            // TTL (Time to live/tiempo de expiración): El dato se autodestruirá después del tiempo definido
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60)
        };

        await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(finalProduct), cacheEntryOptions);
        return Results.Ok(finalProduct);
    }
    catch (HttpRequestException ex)
    {
        return Results.Problem($"Something went wrong with the Price service: {ex.Message}");
    }
    catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
    {
        return Results.Problem($"Price service request time out: {ex.Message}");
    }

}).WithName("GetProductWithCache");

// Endpoint de salud en formato json compatible con HealthChecks UI
app.MapHealthChecks("/health", new HealthCheckOptions
{
   Predicate = _ => true, // Esto hace que se ejecuten todos los health checks registrados en la aplicación
   ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse // Esto formatea la respuesta en un formato compatible con HealthChecks UI, que es una herramienta de monitoreo que nos permite visualizar el estado de salud de nuestra aplicación y sus dependencias de una manera gráfica e intuitiva. 
});

app.MapGet("/api/products/{id}/summary", async (int id, IHttpClientFactory httpClientFactory) =>
{
    var inventoryClient = httpClientFactory.CreateClient("InventoryClient");
    var priceClient = httpClientFactory.CreateClient("PriceClient");

    try
    {
        // Aquí lanzamos ambas peticiones en paralelo
        var inventoryTask = inventoryClient.GetFromJsonAsync<InventoryItemResponse>($"/api/inventory/{id}");
        var priceTask = priceClient.GetFromJsonAsync<PriceItemResponse>($"/api/prices/{id}");

        // Punto de sincronización: Luego de lanzar las peticiones, esperamos a que todas se ejecuten
        await Task.WhenAll(inventoryTask, priceTask);

        // Si llegamos aquí significa que cambas tareas se ejecutaron exitósamente
        var inventoryResult = inventoryTask.Result;
        var priceResult = priceTask.Result;

        // Usando la arquitectura BFF, hacemos la consolidación de la información que le devolveremos al front
        return Results.Ok(
            new
            {
                Id = id,
                Product = inventoryResult.Sku,
                StockDetails = inventoryResult.Stock,
                FinancialDetails = priceResult,
                CalculatedAt = DateTime.UtcNow
            }
        );
    } catch (Exception ex)
    {
        return Results.Problem($"Error fetching product summary: {ex.Message}");
    }
})
.WithName("GetProductSummary")
.WithOpenApi();

app.Run();

// C# tiene un orden para estructurar el código, y es recomendable seguirlo para mantener la legibilidad y organización del código. El orden recomendado es el siguiente:
// antes del app.Run() van las definiciones de los endpoints, y después de app.Run() van las definiciones de los records, clases, interfaces, etc. Esto se hace para mantener una estructura clara y fácil de seguir en el código, donde la lógica principal de la aplicación (definición de endpoints) se encuentra antes de las definiciones de los tipos de datos que se utilizan en esos endpoints.
record InventoryItemResponse(int ProductId, int Stock, string Sku);
record PriceItemResponse(int ProductId, decimal Amount, string Currency);