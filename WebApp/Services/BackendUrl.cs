using Microsoft.Extensions.Configuration;

namespace WebApp.Services;

/// <summary>
/// Menentukan alamat dasar (base URL) API Backend untuk WebApp.
/// Urutan prioritas:
/// 1. Konfigurasi Api:BaseUrl di wwwroot/appsettings.json (dipakai saat deploy)
/// 2. Endpoint yang disuntikkan Aspire: Services__backend__http__0
/// 3. Environment variable BACKEND_URL
/// 4. Default lokal: http://localhost:5134 (lihat AppHost & launchSettings Backend)
/// </summary>
public static class BackendUrl
{
    public const string ConfigKey = "Api:BaseUrl";

    public static string Resolve(IConfiguration? configuration = null)
    {
        var configured = configuration?[ConfigKey];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.Trim().TrimEnd('/');

        var injected = Environment.GetEnvironmentVariable("Services__backend__http__0");
        if (!string.IsNullOrWhiteSpace(injected))
            return injected.Trim().TrimEnd('/');

        var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL");
        if (!string.IsNullOrWhiteSpace(backendUrl))
            return backendUrl.Trim().TrimEnd('/');

        return "http://localhost:5134";
    }
}
