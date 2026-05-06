
// 1. Este es el punto de entrada de la aplicación ASP.NET Core, donde se configura y se inicia el servidor web.
// 2. Se utiliza el método CreateBuilder para configurar los servicios y la aplicación antes de construirla.
// 3. Se añaden servicios al contenedor de dependencias, como los controladores y Swagger para la documentación de la API.
// 4. Se configura Swagger para generar documentación interactiva de la API, lo que facilita a los desarrolladores entender y probar los endpoints disponibles.
// 5. Finalmente, se construye la aplicación y se ejecuta, lo que inicia el servidor web y hace que la API esté disponible para recibir solicitudes.

using Itm.Inventory.Api.Dtos;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer(); // Esto permite que Swagger explore mis endpoints automaticamente
builder.Services.AddSwaggerGen(options =>
{
    // 1. Definir el esquema de seguridad Bearer (tipo HTTP, no ApiKey)
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,   // HTTP = usa Authorization header automáticamente
        Scheme = "bearer",               // minúscula: indica Bearer token, le indica a Swagger que debe prefijar el token con Bearer
        BearerFormat = "JWT",
        Description = "Ingresa solo el token JWT (sin escribir 'Bearer')"
    });

    // 2. Aplicar el esquema globalmente a todos los endpoints protegidos (Todos los endpoints que tengan [Authorize] o .RequireAuthorization() van a tener este mecanismo de seguridad aplicado en la documentación)
    options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer", doc, null), new List<string>() }
    });
}); // Esto nos genera documentación con Swagger/OpenAPI

// BLOQUE DE SEGURIDAD JWT:
// 1. Extraemos la configuración (No quemamos strings mágicos)
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = Encoding.UTF8.GetBytes(jwtSettings["Secret"]!); // Convierte la clave secreta (string) a bytes, que es el formato requerido para la clave de firma (Sello criptográfico) en JWT. El signo de exclamación (!) se utiliza para indicar que estamos seguros de que el valor no será nulo, lo cual es importante para evitar errores en tiempo de ejecución si la configuración no está presente o es incorrecta.

// 2. Registramos la autenticación JWT en el contenedor de dependencias
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings["Issuer"],

            ValidateAudience = true,
            ValidAudience = jwtSettings["Audience"],
            ValidateLifetime = true, // Asegurarse de que el token no haya expirado

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(secretKey), // Clave secreta para validar la firma del token (Sello criptográfico)
        
        };

        // DEPURACIÓN: Ver por qué falla la autenticación
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Console.WriteLine($"*** AUTH FAILED: {context.Exception.Message}");
                Console.WriteLine($"*** Exception Type: {context.Exception.GetType().Name}");
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                Console.WriteLine("*** TOKEN VALIDATED OK ***");
                return Task.CompletedTask;
            },
            OnMessageReceived = context =>
            {
                Console.WriteLine($"*** TOKEN RECEIVED: {context.Token?[..20] ?? "NULL"}...");
                return Task.CompletedTask;
            }
        };
    }
    );
// 3. Registramos la Autorización
builder.Services.AddAuthorization();

// Debemos registrar el servicio de salud
// Le enseñamos a ASP.NET Core cómo responder a las solicitudes de salud (Health Checks) en el endpoint /health, lo que es útil para monitoreo y orquestadores como Kubernetes para verificar que la aplicación esté funcionando correctamente.
builder.Services.AddHealthChecks();

var app = builder.Build(); // Crea la aplicación web basandose en la configuración dada en la inyección de dependencias en el contenedor de dependencias (Osea, en el paso anterior)

// Activación del middleware de autenticación y autorización en la tubería de procesamiento de solicitudes
// Primero validamos quién es el usuario (Autenticación) y luego validamos qué puede hacer ese usuario (Autorización). Es importante que el orden de estos middlewares sea correcto, ya que la autorización depende de la autenticación para saber quién es el usuario y qué claims tiene.
app.UseAuthentication(); // Esto activa el middleware de autenticación, que se encarga de validar los tokens JWT en las solicitudes entrantes. Si un token es válido, el usuario se autentica y se le asignan los claims correspondientes (como roles o permisos). Si el token no es válido o no se proporciona, la solicitud será rechazada con un error de autenticación (401 Unauthorized).
app.UseAuthorization(); // Esto activa el middleware de autorización, que se encarga de verificar si el usuario autenticado tiene los permisos necesarios para acceder a un recurso específico. Por ejemplo, si un endpoint requiere que el usuario tenga un rol específico, el middleware de autorización verificará los claims del usuario para determinar si tiene ese rol. Si el usuario no tiene los permisos necesarios, la solicitud será rechazada con un error de autorización (403 Forbidden).


// 4. Proteger los endpoints con el atributo [Authorize] para que solo usuarios autenticados puedan acceder a ellos. Esto se hace a nivel de cada endpoint, y el middleware de autorización se encargará de validar los permisos del usuario antes de permitir el acceso al recurso.
// Agregamos .RequireAuthorization() a cada endpoint para protegerlos, lo que indica que solo los usuarios autenticados pueden acceder a esos endpoints. El middleware de autorización se encargará de validar el token JWT y los claims del usuario para determinar si tiene acceso al recurso solicitado.

// Si estamos en desarrollo, habilitamos Swagger para que podamos ver la documentación de la API en el navegador
// Un middleware de una forma técnica pero simple es un componente que se ejecuta en la tubería de procesamiento de solicitudes de ASP.NET Core. Los middlewares pueden realizar tareas como autenticación, manejo de errores, logging, etc. En este caso, el middleware de Swagger genera la documentación de la API y la hace accesible a través de una interfaz web.
// La tubería de procesamiento de solicitudes es el flujo que sigue una solicitud HTTP desde que llega al servidor hasta que se envía la respuesta. Los middlewares se ejecutan en orden, y cada uno puede decidir si pasa la solicitud al siguiente middleware o si maneja la solicitud por completo. En este caso, el middleware de Swagger se encarga de generar la documentación de la API y responder a las solicitudes relacionadas con esa documentación.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger(); // Esto habilita el middleware de Swagger, que genera la documentación de la API en tiempo de ejecución
    app.UseSwaggerUI(); // Esto habilita la interfaz de usuario de Swagger, que nos permite interactuar con la documentación de la API a través del navegador
}

// app.UseHttpsRedirection(); // Middleware para redirigir automáticamente peticiones HTTP a HTTPS (más seguro)

var inventoryDb = new List<InventoryItemDto>
{
    new InventoryItemDto(1, 50, "Laptop Asus"),
    new InventoryItemDto(2, 0, "Keyboard Gigabyte"),
    new InventoryItemDto(3, 26, "Samsung Galaxy S26")

};

// Esto es una minimal API, que es una forma de crear endpoints de manera rápida y sencilla sin necesidad de definir controladores o clases adicionales. En este caso, se define un endpoint GET en la ruta "/api/inventory/{id}" que recibe un parámetro "id" de tipo entero. El endpoint busca en la lista de inventario el item que coincida con el ID proporcionado y devuelve una respuesta HTTP adecuada (200 OK si se encuentra el item, 404 Not Found si no se encuentra).
app.MapGet("/api/inventory/{id}", (int id) =>
{
    var item = inventoryDb.FirstOrDefault(item => item.ProductId == id);

    if (item is null)
    {
        return Results.NotFound();
    }

    return Results.Ok(item);
})
.WithName("GetInventoryById") // Nombre del endpoint para facilitar su identifiación en la documentación generada por Swagger
.WithOpenApi()
.RequireAuthorization(); // Esto protege el endpoint, indicando que solo los usuarios autenticados pueden acceder a él. El middleware de autorización se encargará de validar el token JWT y los claims del usuario para determinar si tiene acceso al recurso solicitado.

app.MapPost("/api/inventory/reserve", (InventoryReserveDto request) =>
{
    if (request.ProductId <= 0 || request.Quantity <= 0)
    {
        return Results.BadRequest("Invalid request data. ProductId and Quantity must be greater than zero.");
    }

    var item = inventoryDb.FirstOrDefault(item => item.ProductId == request.ProductId);

    if (item is null)
    {
        return Results.NotFound($"Product with ID {request.ProductId} not found.");
    }

    if (item.Stock < request.Quantity)
    {
        return Results.BadRequest($"Insufficient stock for product ID {request.ProductId}. Available stock: {item.Stock}.");
    }

    item.Stock -= request.Quantity; // Esto simula la reserva de inventario, restando la cantidad solicitada del stock disponible

    return Results.Ok(new { request.ProductId, ReservedQuantity = request.Quantity, RemainingStock = item.Stock, Message = "Inventory reserved successfully." });

}).WithName("ReserveInventory").WithOpenApi();

app.MapPost("/api/inventory/release", (InventoryReserveDto request) =>
{
    if (request.ProductId <= 0 || request.Quantity <= 0)
    {
        return Results.BadRequest("Invalid request data. ProductId and Quantity must be greater than zero.");
    }

    var item = inventoryDb.FirstOrDefault(item => item.ProductId == request.ProductId);

    if (item is null)
    {
        return Results.NotFound($"Product with ID {request.ProductId} not found.");
    }


    item.Stock += request.Quantity; // Esto simula la liberación de inventario, sumando la cantidad liberada al stock disponible

    return Results.Ok(new { request.ProductId, ReleasedQuantity = request.Quantity, RemainingStock = item.Stock, Message = "Inventory released successfully." });

}).WithName("ReleaseInventory").WithOpenApi();

// Exponemos un endpoint de salud para que los orquestadores (como Kubernetes) puedan verificar que la aplicación está funcionando correctamente. Este endpoint responde con un estado 200 OK si la aplicación está saludable, lo que es útil para monitoreo y gestión de la aplicación en producción.
// El Gateway o nosotros podremos preguntar por la salud del microrservicio
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var result = JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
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

app.Run(); // Esto inicia la aplicación web y comienza a escuchar las solicitudes entrantes en el puerto configurado (por defecto, suele ser el puerto 5000 para HTTP y 5001 para HTTPS)

record InventoryReserveDto(int ProductId, int Quantity);