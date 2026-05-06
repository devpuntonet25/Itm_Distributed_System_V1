using MassTransit;
using Itm.Notification.Api.Consumers;
using Itm.Notification.Api.Hubs;
var builder = WebApplication.CreateBuilder(args);

// 1. Registro de servicios
// Signal R: Registramos el servicio de SignalR para habilitar la comunicación en tiempo real entre el servidor y los clientes. Esto nos permitirá enviar notificaciones en tiempo real a los clientes conectados al NotificationHub.
// Preparamos el motor para manejar conexiones persistentes con los clientes, lo que nos permitirá enviar notificaciones en tiempo real
builder.Services.AddSignalR();


// MassTransit: Configuración de RabbitMQ para consumir eventos de la nube. En este caso, estamos configurando MassTransit para que se conecte a RabbitMQ y escuche en la "fila" llamada "notifications-queue" por eventos del tipo OrderCreatedEvent. Cuando llegue un evento de ese tipo, MassTransit lo enviará al OrderCreatedConsumer para que lo procese. Esto nos permitirá recibir eventos de la nube (por ejemplo, cuando se cree una nueva orden en el sistema) y reaccionar a ellos (por ejemplo, enviando una notificación a los clientes conectados).
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderCreatedConsumer>(); // Registramos el consumior
    x.UsingRabbitMq((context, cfg) =>
    {
        // Esta configuración debe ir en un archivo de variables de entorno y es el mismo que se usa en el order.api
        cfg.Host("amqps://grzmjtps:iXEPXlLOinIf16Cnx-3vTa7l0nS0es2-@campbell.lmq.cloudamqp.com/grzmjtps");

        // Configuramos el nombre de la "fila" donde el obrero va a escuchar los eventos, esta fila es como una bandeja de entrada, cada vez que llegue un evento del tipo OrderCreatedEvent, el consumidor lo va a recibir y procesar
        cfg.ReceiveEndpoint("notifications-queue", e =>
        {
           e.ConfigureConsumer<OrderCreatedConsumer>(context); // Le decimos a MassTransit que cuando llegue un evento del tipo OrderCreatedEvent, lo envíe al OrderCreatedConsumer para que lo procese 
        });
    });
});

var app = builder.Build();
app.MapGet("/", () => "Notification API activa y con soporte de WebSockets (SignalR)...");

// Signal R Hub: Exponemos la ruta TCP por donde se conecta la App Móvil para recibir las notificaciones en tiempo real.
app.MapHub<NotificationHub>("/hubs/notifications");
app.Run();