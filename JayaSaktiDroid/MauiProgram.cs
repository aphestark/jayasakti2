using JayaSaktiDroid.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace JayaSaktiDroid;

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
			});

		builder.Services.AddMauiBlazorWebView();

		// Konfigurasi: AppKey & base URL API (sama dengan WebApp).
		builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
		{
			["AppSecurity:AppKey"] = "806264225615196",
			["App:StoreName"] = "Jaya Sakti 2",
			["App:Tagline"] = "Panel Administrasi"
		});

		// Auth (pola sama dengan WebApp/Program.cs).
		builder.Services.AddAuthorizationCore();
		builder.Services.AddScoped<AuthenticationStateProvider, TokenAuthenticationStateProvider>();
		builder.Services.AddScoped<AuthService>();

		// Layanan bersama.
		builder.Services.AddSingleton<BackendApiClient>();
		builder.Services.AddSingleton<StoreSettings>();
		builder.Services.AddSingleton<MauiStorage>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
