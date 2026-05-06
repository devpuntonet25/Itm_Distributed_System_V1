using Itm.Store.Mobile.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Itm.Store.Mobile;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

			// Registro de arquitectura
			// 1. Registramos el peaje de seguridad (AuthHandler) para que se ejecute en cada solicitud HTTP que hagamos desde la aplicación móvil. De esta forma, el AuthHandler se encargará de agregar el token de autenticación a cada solicitud automáticamente.
			builder.Services.AddTransient<AuthHandler>();

			// 2. Registrar el cliente HTTP apuntando únicamente a la API Gateway, que es el único punto de entrada a nuestro sistema. De esta forma, todas las solicitudes HTTP que hagamos desde la aplicación móvil pasarán por el AuthHandler para agregar el token de autenticación, y luego serán enviadas a la API Gateway, que se encargará de enrutar las solicitudes al servicio backend correspondiente.
			builder.Services.AddHttpClient("ApiGatewayClient", client =>
			{
				// El emulador de Android no puede acceder a localhost, por eso usamos la IP especial
				// Esa IP especial es la 10.0.2.2, que es una dirección IP que el emulador de Android asigna a la máquina host (tu computadora). Esto permite que la aplicación móvil en el emulador pueda comunicarse con los servicios que se están ejecutando en tu máquina local, como la API Gateway.
				// Si se prueba en un dispositivo físico, se tendría que usar la IP local de la máquina host en la red Wi-Fi, por ejemplo: http://192.168.1.100:5000
				client.BaseAddress = new Uri("http://10.0.2.2:5275"); // Se apunta a la API Gateway, que es el único punto de entrada a nuestro sistema
			})
			.AddHttpMessageHandler<AuthHandler>(); // Agregamos el peaje de seguridad (AuthHandler) para que se ejecute en cada solicitud HTTP

			// 3. Registramos la vista principal de la aplicación (MainPage)
			builder.Services.AddTransient<MainPage>();
#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
