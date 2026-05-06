using Microsoft.AspNetCore.SignalR.Client; // Cliente de SignalR para conectarnos al Hub y recibir notificaciones en tiempo real
namespace Itm.Store.Mobile;

public partial class MainPage : ContentPage
{
	private readonly IHttpClientFactory _httpClientFactory;
	private HubConnection _hubConnection; // Conexión al Hub de SignalR para recibir notificaciones en tiempo real
	// Inyectamos la fábrica tal como lo hacemos en el Backend
	public MainPage(IHttpClientFactory httpClientFactory)
	{
		InitializeComponent();
		_httpClientFactory = httpClientFactory;

		// Inicializamos la conexión al Hub de SignalR
		InitializeSignalR();
	}

	private async void InitializeSignalR()
	{
		// 1. Configuramos la conexión al Hub
		_hubConnection = new HubConnectionBuilder()
			.WithUrl("http://10.0.2.2:5275/hubs/notifications") // URL del Hub de SignalR a través del API Gateway
			.WithAutomaticReconnect() // Habilitamos la reconexión automática en caso de que la conexión se pierda
			.Build();
		
		// 2. Registra el "listener": qué hacer cuando llegue "TicketReady"
		_hubConnection.On<string>("TicketReady", (mensajeDelServidor) =>
		{
			MainThread.BeginInvokeOnMainThread(() =>
			{
				// Aquí recibimos la notificación en tiempo real desde el servidor, y podemos mostrarla en pantalla. En este caso, simplemente mostramos un alert con el mensaje recibido.
				ResultLabel.Text = $"Notificación push recibida: {mensajeDelServidor}";
				ResultLabel.TextColor = Colors.Purple;
			});
		});

		// 3. Encendemos el radio para empezar a escuchar mensajes del servidor
		// Abre la conexión WebSocket al arrancar la app
		try
		{
			await _hubConnection.StartAsync();
			ResultLabel.Text = "Conectado al servicio de notificaciones en tiempo real.";
			ResultLabel.TextColor = Colors.Green;
		}
		catch (Exception ex)
		{
			Console.WriteLine($"Error al conectar con el SignalR Hub: {ex.Message}");
			MainThread.BeginInvokeOnMainThread(() =>
			{
				ResultLabel.Text = $"Error SignalR: {ex.Message}";
				ResultLabel.TextColor = Colors.Red;
			});
		}
	}

	private async void OnLoginClicked(object sender, EventArgs e)
	{
		// Simulamos que fuimos a un servidor de Identidad (IdentityServer / Auth0)
        // y nos devolvió este JWT. En un caso real, haríamos un POST /api/login.
        // Debe coincidir con Issuer = ItmIdentityServer, Audience = ItmStoreApis y SecretKey = ITM-Super-Secret-Key-For-JWT-Class-2026-Nivel5
        // configurados en Itm.Inventory.Api/appsettings.json.
		string simulatedToken = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJJdG1JZGVudGl0eVNlcnZlciIsImF1ZCI6Ikl0bVN0b3JlQXBpcyIsImVtYWlsIjoiYWRtaW5AaXRtLmVkdS5jbyIsInJvbGUiOiJBZG1pbmlzdHJhZG9yIn0.PaSdxe8NkHzbkrTA40janIgKn4gnVp63yWh_cenvUDw"; //"PASTE_AQUI_UN_JWT_VALIDO_PARA_ItmIdentityServer_ItmStoreApis" Validar en la pagina https://www.jwt.io/
	
		// SEGURIDAD NIVEL 5: Lo guardamos en la bóveda criptográfica del celular (Secure Storage)
		await SecureStorage.Default.SetAsync("jwt_token", simulatedToken);

		ResultLabel.Text = "Login exitoso. Token guardado en Secure Storage.";
		ResultLabel.TextColor = Colors.Green;
	}

	private async void OnGetDataClicked(object sender, EventArgs e)
	{
		try
		{
			ResultLabel.Text = "Consultando Gateway...";
			ResultLabel.TextColor = Colors.Orange;

			// 1. Pedimos el cliente configurado (Él ya sabe que debe ir al Gateway y usar el AuthHandler)
			var client = _httpClientFactory.CreateClient("ApiGatewayClient");

			// 2. Hacemos la petición HTTp al Gateway
			var response = await client.GetAsync("/bodega/1");

			if (response.IsSuccessStatusCode)
			{
				// Si el gateway y los microservicios responden 20 OK
				var data = await response.Content.ReadAsStringAsync();
				ResultLabel.Text = $"Éxito: \n{data}";
				ResultLabel.TextColor = Colors.Green;
			}
			else
			{
				ResultLabel.Text = $"ERROR {response.StatusCode}:\n{await response.Content.ReadAsStringAsync()}";
				ResultLabel.TextColor = Colors.Red;
			}
		}
		catch(Exception ex)
		{
			// Atrapamos errores de red (Ej: El Gateway no está corriendo, o el celular no tiene conexión a internet)
			ResultLabel.Text = $"ERROR DE CONEXIÓN:\n{ex.Message}";
			ResultLabel.TextColor = Colors.Red;
		}
	}
}
