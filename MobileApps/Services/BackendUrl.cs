namespace MobileApps.Services;

/// <summary>
/// Menentukan alamat dasar (base URL) API Backend.
/// Urutan prioritas:
/// 1. IP server yang disimpan user (localStorage, diatur di halaman Login).
/// 2. Endpoint yang disuntikkan Aspire: Services__backend__http__0
///    (muncul saat MobileApps dijalankan lewat AppHost).
/// 3. Environment variable BackendUrl.
/// 4. Default lama: http://localhost:5134.
/// </summary>
public static class BackendUrl
{
    public static string Resolve(string? savedIp)
    {
        if (!string.IsNullOrWhiteSpace(savedIp))
        {
            var ip = savedIp.Trim();
            return ip.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? ip.TrimEnd('/')
                : $"http://{ip.TrimEnd('/')}";
        }

        var injected = Environment.GetEnvironmentVariable("Services__backend__http__0");
        if (!string.IsNullOrWhiteSpace(injected))
            return injected.Trim().TrimEnd('/');

        var backendUrl = Environment.GetEnvironmentVariable("BackendUrl");
        if (!string.IsNullOrWhiteSpace(backendUrl))
            return backendUrl.Trim().TrimEnd('/');

        return "http://localhost:5134";
    }
}
