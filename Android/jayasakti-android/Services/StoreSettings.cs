using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Text.Json;

namespace jayasakti_android.Services;

public sealed class StoreSettings(BackendApiClient api, BrowserStorage storage, IConfiguration configuration)
{
    private const string CacheKey = "app.store.cache";
    public const string FallbackStoreName = "Jaya Sakti 2";
    public const string FallbackTagline = "Panel Administrasi";
    private Task? _initTask;
    public string StoreName { get; private set; } = configuration["App:StoreName"] ?? FallbackStoreName;
    public string Tagline { get; private set; } = configuration["App:Tagline"] ?? FallbackTagline;
    public string Initials => string.Concat(StoreName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3).Select(x => x[0])).ToUpperInvariant();

    public Task EnsureInitializedAsync() => _initTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        var cached = await storage.GetAsync(CacheKey);
        if (!string.IsNullOrWhiteSpace(cached)) Apply(cached);
        try
        {
            var info = await api.Http.GetFromJsonAsync<StoreInfo>("/api/settings/store");
            if (info != null && !string.IsNullOrWhiteSpace(info.StoreName))
            {
                StoreName = info.StoreName; Tagline = string.IsNullOrWhiteSpace(info.Tagline) ? FallbackTagline : info.Tagline;
                await storage.SetAsync(CacheKey, JsonSerializer.Serialize(info));
            }
        }
        catch { }
    }

    private void Apply(string json)
    {
        try { var info = JsonSerializer.Deserialize<StoreInfo>(json); if (info != null && !string.IsNullOrWhiteSpace(info.StoreName)) { StoreName = info.StoreName; Tagline = info.Tagline ?? FallbackTagline; } } catch { }
    }

    private sealed class StoreInfo { public string StoreName { get; set; } = string.Empty; public string? Tagline { get; set; } }
}