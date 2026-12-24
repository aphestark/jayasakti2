namespace WebApp.Services;

/// <summary>
/// Menentukan alamat dasar (base URL) API Backend untuk WebApp.
/// Urutan prioritas sama dengan MobileApps/Services/BackendUrl.cs:
/// 1. Endpoint yang disuntikkan Aspire: Services__backend__http__0
/// 2. Environment variable BACKEND_URL
/// 3. Default lokal: http://localhost:5134 (lihat AppHost & launchSettings Backend)
/// </summary>
public static class BackendUrl
{
    public static string Resolve()
    {
        var injected = Environment.GetEnvironmentVariable("Services__backend__http__0");
        if (!string.IsNullOrWhiteSpace(injected))
            return injected.Trim().TrimEnd('/');

        var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL");
        if (!string.IsNullOrWhiteSpace(backendUrl))
            return backendUrl.Trim().TrimEnd('/');

        return "http://localhost:5134";
    }
}
