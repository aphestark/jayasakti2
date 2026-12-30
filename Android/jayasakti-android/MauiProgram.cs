using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using jayasakti_android.Services;

namespace jayasakti_android;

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

		builder.Configuration.AddJsonFile("wwwroot/appsettings.json", optional: true, reloadOnChange: false);
		builder.Services.AddSingleton<IConfiguration>(builder.Configuration);
		builder.Services.AddMauiBlazorWebView();
		builder.Services.AddSingleton<BackendApiClient>();
		builder.Services.AddSingleton<BrowserStorage>();
		builder.Services.AddScoped<AuthService>();
		builder.Services.AddSingleton<StoreSettings>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
