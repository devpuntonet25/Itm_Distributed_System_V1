using Microsoft.AspNetCore.SignalR;
namespace Itm.Notification.Api.Hubs;

// Esta clase hereda de Hub, lo que la convierte en un Hub de SignalR. Un Hub es un punto de conexión centralizado que permite a los clientes conectarse y comunicarse con el servidor en tiempo real. En este caso, el NotificationHub se utilizará para enviar notificaciones en tiempo real a los clientes conectados.
// Por el momento no necesitamos agregar ningún método a esta clase, porque el servidor será quien hable hacia el cliente (Servidor -> Cliente), y no al revés. 
public class NotificationHub : Hub
{
    // Opcional: Podriamos registrar cuando un usuario se conecta o desconecta, para llevar un control de los cliente activos. Por ejemplo, podríamos mantener una lista de los clientes conectados y sus IDs de conexión, para enviar notificaciones específicas a ciertos clientes.
    public override Task OnConnectedAsync()
    {
        Console.WriteLine($"[SignalR] Cliente conectado: {Context.ConnectionId}");
        return base.OnConnectedAsync();
    }
}