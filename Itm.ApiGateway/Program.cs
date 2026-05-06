using Itm.ApiGateway.Middlewares;

var builder = WebApplication.CreateBuilder(args);
// 1. Agregamos YARP a la caja de herramientas (Depdendency Injection)
// Le decimos que lea la configuración del archivo appsettings.json
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

// Configuramos el dashboard de salud para monitorear el estado de los servicios backend.
builder.Services.AddHealthChecksUI(setupSettings: setup =>
{
   // Aquí matriculamos los pacientes (los servicios backend) que queremos monitorear. Cada paciente es un servicio backend que queremos verificar su salud.
   setup.AddHealthCheckEndpoint("Inventory API", "http://localhost:5299/health");
   setup.AddHealthCheckEndpoint("Order API", "http://localhost:5063/health");
   setup.AddHealthCheckEndpoint("Prices API", "http://localhost:5204/health"); 
})
.AddInMemoryStorage(); // Usamos un almacenamiento en memoria para guardar el estado de los pacientes (servicios backend) que estamos monitoreando. En producción, podríamos usar una base de datos o un almacenamiento persistente para guardar esta información.

var app = builder.Build();

// Esto es un middleware personalizado que se ejecuta en cada solicitud entrante. Su función es generar o propagar un Correlation ID, que es un identificador
// Es muy importante que se llame antes del MapReverseProxy, para que el Correlation ID esté disponible en las solicitudes que se enrutan a los servicios backend. De esta forma, cada servicio backend puede incluir el Correlation ID en sus logs, lo que nos permite rastrear la transacción completa a través de los diferentes servicios.
app.UseMiddleware<CorrelationIdMiddleware>();

// Habilitamos el soporte de WebSockets en el gateway para que YARP pueda
// hacer el upgrade HTTP → WebSocket y así SignalR pueda funcionar correctamente.
// Sin esta línea, el handshake de SignalR es bloqueado aquí y nunca llega a la Notification API.
app.UseWebSockets();

// 2. Activamos el middleware de YARP para que procese las solicitudes entrantes y las enrute
app.MapReverseProxy();

// Activar el panel gráfico de salud en la ruta /monitor, donde podemos ver el estado de los servicios backend que estamos monitoreando. Este panel nos muestra si cada servicio está saludable o no, lo que es útil para detectar problemas en el sistema.
app.MapHealthChecksUI(options =>
{
    options.UIPath = "/monitor"; // Ruta donde estará disponible el dashboard de salud
});

app.Run();
