using JayaSakti.Contracts;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Text.Json;

namespace JayaSaktiDroid.Services;

/// <summary>
/// Sumber tunggal identitas aplikasi/toko (nama toko &amp; tagline).
/// Nilai disimpan di DATABASE (tabel app_setting) melalui
/// GET /api/settings/store; Preferences hanya menjadi cache cadangan.
/// </summary>
public class StoreSettings
{
    private const string CacheKey = "app.store.cache";

    public const string FallbackStoreName = "Jaya Sakti 2";
    public const string FallbackTagline = "Panel Administrasi";

    private readonly BackendApiClient _api;
    private readonly MauiStorage _storage;
    private readonly IConfiguration _config;

    private Task? _initTask;

    public StoreSettings(BackendApiClient api, MauiStorage storage, IConfiguration config)
    {
        _api = api;
        _storage = storage;
        _config = config;

        StoreName = ReadDefault("App:StoreName", FallbackStoreName);
        Tagline = ReadDefault("App:Tagline", FallbackTagline);
    }

    public string StoreName { get; private set; }
    public string Tagline { get; private set; }

    public event Action? Changed;

    public Task EnsureInitializedAsync() => _initTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        var cached = await _storage.GetAsync(CacheKey);
        if (!string.IsNullOrWhiteSpace(cached))
            ApplyCached(cached);

        try
        {
            var info = await _api.Http.GetFromJsonAsync<StoreInfo>("/api/settings/store");
            if (info != null && !string.IsNullOrWhiteSpace(info.StoreName))
            {
                StoreName = info.StoreName;
                Tagline = string.IsNullOrWhiteSpace(info.Tagline) ? FallbackTagline : info.Tagline;
                await WriteCacheAsync(StoreName, Tagline);
            }
        }
        catch
        {
            // Backend tidak terjangkau: tetap pakai nilai cache/konfigurasi.
        }
    }

    public async Task<string?> SaveAsync(string storeName, string tagline)
    {
        var cleanName = (storeName ?? string.Empty).Trim();
        if (cleanName.Length == 0)
            return "Nama toko tidak boleh kosong.";

        var cleanTagline = (tagline ?? string.Empty).Trim();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, "/api/settings/store")
            {
                Content = JsonContent.Create(new { storeName = cleanName, tagline = cleanTagline })
            };

            var response = await _api.Http.SendAsync(request);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                return "Sesi sudah kedaluwarsa. Silakan login ulang.";

            if (!response.IsSuccessStatusCode)
                return "Gagal menyimpan. Coba lagi.";

            var info = await response.Content.ReadFromJsonAsync<StoreInfo>();
            StoreName = info?.StoreName ?? cleanName;
            Tagline = string.IsNullOrWhiteSpace(info?.Tagline) ? FallbackTagline : info!.Tagline;

            await WriteCacheAsync(StoreName, Tagline);
            Changed?.Invoke();

            return null;
        }
        catch (HttpRequestException)
        {
            return "Tidak dapat terhubung ke server. Pastikan Backend berjalan.";
        }
        catch (Exception ex)
        {
            return $"Terjadi kesalahan: {ex.Message}";
        }
    }

    public string Initials
    {
        get
        {
            var words = (StoreName ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (words.Length == 0)
                return "?";

            if (words.Length == 1)
            {
                var single = words[0];
                return single.Length <= 3
                    ? single.ToUpperInvariant()
                    : single[..3].ToUpperInvariant();
            }

            var letters = words.Select(w => char.ToUpperInvariant(w[0])).ToList();
            if (letters.Count > 3)
                letters = new List<char> { letters[0], letters[1], letters[^1] };

            return new string(letters.ToArray());
        }
    }

    private void ApplyCached(string json)
    {
        try
        {
            var cached = JsonSerializer.Deserialize<StoreInfo>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (cached != null && !string.IsNullOrWhiteSpace(cached.StoreName))
            {
                StoreName = cached.StoreName;
                Tagline = string.IsNullOrWhiteSpace(cached.Tagline) ? FallbackTagline : cached.Tagline;
            }
        }
        catch
        {
            // cache rusak: abaikan
        }
    }

    private Task WriteCacheAsync(string name, string tagline) =>
        _storage.SetAsync(CacheKey, JsonSerializer.Serialize(new { storeName = name, tagline }));

    private string ReadDefault(string key, string fallback)
    {
        var value = _config[key];
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
