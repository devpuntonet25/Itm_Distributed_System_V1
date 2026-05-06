namespace Itm.ApiGateway.Middlewares;
public class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private const string CorrelationIdHeader = "X-Correlation-ID";

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 1. Verificamos si la petición ya trae un ID (ej. desde el FrontEnd) 
        if (!context.Request.Headers.TryGetValue(CorrelationIdHeader, out var correlationId))
        {
            // 2. Si no lo trae, el Gateway genera uno nuevo
            correlationId = Guid.NewGuid().ToString();
            context.Request.Headers.Append(CorrelationIdHeader, correlationId);
        }

        // 3. Inyectamos el ID en la respuesta para que el cliente sepa cuál fue su transacción
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.Append(CorrelationIdHeader, correlationId);
            return Task.CompletedTask;
        });

        // 4. Continuamos el viaje de la petición hacia YARP
        await _next(context);
    }

}