using MassTransit;
using Itm.Shared.Events;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR;
using Itm.Notification.Api.Hubs; // Referencia al Hub de SignalR para enviar notificaciones a los clientes conectados

namespace Itm.Notification.Api.Consumers;

// Heredamos de IConsumer<T> que le dice al motor de MassTransit: "Despiertame cuando llegue este tipo de evento"
public class OrderCreatedConsumer : IConsumer<OrderCreatedEvent>
{
    private readonly ILogger<OrderCreatedConsumer> _logger;
    private readonly IHubContext<NotificationHub> _hubContext; // Inyectamos el contexto del Hub de SignalR para enviar notificaciones a los clientes conectados

    public OrderCreatedConsumer(ILogger<OrderCreatedConsumer> logger, IHubContext<NotificationHub> hubContext)
    {
        _logger = logger;
        _hubContext = hubContext;
    }
    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        _logger.LogInformation("Procesando evento de RabbitMQ para orden: {OrderId}", context.Message.OrderId);
        
        // Simulamos tiempo de procesamiento pesado (generación de PDF, pago, etc.)
        await Task.Delay(3000);

        // Magia en tiempo real
        // Le vamos a decir al HUB: "Mandale un mensaje a todos los clientes conectados un evento llamado TicketReady"

        var message = $"¡Tu boleta para el producto {context.Message.ProductId} ha sido confirmada!";
        // Esto enviará una notificación en tiempo real a todos los clientes conectados al NotificationHub, y el cliente móvil podrá escuchar el evento "TicketReady" para mostrar la notificación push en pantalla.
        // Si queremos enviar a un solo cliente específico, podríamos usar _hubContext.Clients.Client(connectionId).SendAsync(...) donde connectionId es el ID de conexión del cliente al que queremos enviar la notificación.
        await _hubContext.Clients.All.SendAsync("TicketReady", message); // "TicketReady" es el nombre del evento que el cliente móvil va a escuchar para mostrar la notificación push en pantalla
        _logger.LogInformation("Notificación push enviada via SignalR");

        // MassTransit extrae el CorrelationId mágicamente
        var correlationId = context.CorrelationId?.ToString() ?? "SIN-ID";
        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            var data = context.Message; // Aquí tenemos acceso a los datos del evento -> leemos el paquete que llegó
            // Console.WriteLine("\n====================");
            // Console.WriteLine("[Enviando recibo de compra]");
            // Console.WriteLine($"Para: {data.CustomerEmail}");
            // Console.WriteLine($"Orden: {data.OrderId}");
            // Console.WriteLine($"Monto a pagar: {data.TotalAmount}");
            // Console.WriteLine("====================\n ");
            _logger.LogInformation("Procesando recibo. Enviando a: {Email} correlationId: {CorrelationId}", data.CustomerEmail, correlationId); 
            await Task.Delay(2000);
            _logger.LogInformation("Correo enviado exitosamente.");
        }       
    }
}