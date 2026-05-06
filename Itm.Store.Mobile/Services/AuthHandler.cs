namespace Itm.Store.Mobile.Services;

// DelegatingHandler: Es un "peaje" por dónde pasan todas las solicitudes HTTP que hacemos desde el HttpClient. Nos permite interceptar esas solicitudes y modificar su contenido antes de que sean enviadas al servidor. En este caso, lo usamos para agregar el token de autenticación a cada solicitud HTTP que hacemos desde la aplicación móvil, sin tener que preocuparnos por agregarlo manualmente en cada llamada a la API. Es una forma elegante y centralizada de manejar la autenticación en toda la aplicación.
public class AuthHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // 1. Buscamos el token en la bóveda de seguridad del celular (Secure Storage)
        var token = await SecureStorage.GetAsync("jwt_token");

        // 2. Si el usuario está autenticado (hay token), se lo agregamos a la petición HTTP
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}