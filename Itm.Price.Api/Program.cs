using Itm.Price.Api.Dtos;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme= "Bearer",
        BearerFormat = "JWT",
        Description = "Ingresa solo el token JWT (sin escribir 'Bearer')"
    });

    options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", doc, null), new List<string>()
        }
    });
});

var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = Encoding.UTF8.GetBytes(jwtSettings["Secret"]!);

// Ahora podemos registrar la autentiación JWT en el contenedor de dependencias
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings["Issuer"],

            ValidateAudience = true,
            ValidAudience = jwtSettings["Audience"],

            ValidateLifetime = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(secretKey)
        };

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

    });


// Registramos la autorización (Esto es para determinar a qué tiene acceso el usuario autenticado)
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Activamos los middleware en el orden correcto, primero autenticación y luego autorización
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

var priceDb = new List<PriceItemDto>
{
    new PriceItemDto(1, 1000, "US"),
    new PriceItemDto(2, 200, "US"),
    new PriceItemDto(3, 1050, "US")
};

app.MapGet("/api/prices/{id}", (int id) =>
{
    var item = priceDb.FirstOrDefault(item => item.ProductId == id);

    return item is not null ? Results.Ok(item) : Results.NotFound();
})
.WithName("GetProductPriceById")
.WithOpenApi()
.RequireAuthorization();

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

app.Run();