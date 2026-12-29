using Microsoft.Extensions.Configuration;

namespace JayaSaktiDroid.Services;

/// <summary>
/// HttpClient khusus API Backend untuk MAUI (base address dari BackendUrl).
/// Tidak memerlukan handler WASM: HttpClientHandler desktop/mobile mengelola
/// cookie sesi secara otomatis.
/// </summary>
public class BackendApiClient
{
    public HttpClient Http { get; }

    public BackendApiClient(IConfiguration configuration)
    {
        var appKey = configuration["AppSecurity:AppKey"] ?? DefaultAppKey;
        if (appKey.Length != 15 || appKey.Any(c => c is < '0' or > '9'))
            throw new InvalidOperationException("AppSecurity:AppKey must be configured as exactly 15 digits.");

        Http = new HttpClient(new HttpClientHandler
        {
            CookieContainer = new System.Net.CookieContainer(),
            UseCookies = true
        })
        {
            BaseAddress = new Uri(BackendUrl.Resolve(configuration)),
            Timeout = TimeSpan.FromSeconds(15)
        };
        Http.DefaultRequestHeaders.Add("X-App-Key", appKey);
    }

    public const string DefaultAppKey = "806264225615196";
}

/// <summary>
/// Menentukan alamat dasar (base URL) API Backend untuk MAUI. Urutan prioritas:
/// 1. Konfigurasi Api:BaseUrl
/// 2. Endpoint yang disuntikkan Aspire: Services__backend__http__0
/// 3. Environment variable BACKEND_URL
/// 4. Default produksi: https://jayasaktiapi.edigitalinformatika.my.id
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

        return "https://jayasaktiapi.edigitalinformatika.my.id";
    }
}

/// <summary>
/// Penyimpanan key-value sederhana untuk MAUI (menggantikan BrowserStorage/IJSRuntime
/// versi WebApp). Memakai Microsoft.Maui.Storage.Preferences.
/// </summary>
public class MauiStorage
{
    public Task SetAsync(string key, string value)
    {
        Microsoft.Maui.Storage.Preferences.Set(key, value);
        return Task.CompletedTask;
    }

    public Task<string?> GetAsync(string key)
    {
        var value = Microsoft.Maui.Storage.Preferences.Get(key, string.Empty);
        return Task.FromResult(string.IsNullOrEmpty(value) ? null : value);
    }

    public Task RemoveAsync(string key)
    {
        Microsoft.Maui.Storage.Preferences.Remove(key);
        return Task.CompletedTask;
    }
}
