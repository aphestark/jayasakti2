using JayaSakti.Contracts;
using System.Net.Http.Json;
using System.Text.Json;

namespace WebApp.Services;

/// <summary>
/// Sumber tunggal identitas aplikasi/toko (nama toko & tagline).
///
/// Nilai disimpan di DATABASE (tabel app_setting) melalui
/// GET /api/settings/store dan PUT /api/settings/store, sehingga berlaku
/// untuk semua komputer/browser. appsettings.json hanya menjadi cadangan
/// bila backend belum bisa dihubungi.
/// </summary>
public class StoreSettings
{
    private const string CacheKey = "app.store.cache";

    /// <summary>Nama toko bila backend & konfigurasi tidak tersedia.</summary>
    public const string FallbackStoreName = "Jaya Sakti 2";

    public const string FallbackTagline = "Panel Administrasi";

    private readonly BackendApiClient _api;
    private readonly BrowserStorage _storage;
    private readonly IConfiguration _config;

    private Task? _initTask;

    public StoreSettings(BackendApiClient api, BrowserStorage storage, IConfiguration config)
    {
        _api = api;
        _storage = storage;
        _config = config;

        // Nilai awal: konfigurasi lokal, lalu ditimpa nilai DB saat inisialisasi.
        StoreName = ReadDefault("App:StoreName", FallbackStoreName);
        Tagline = ReadDefault("App:Tagline", FallbackTagline);
    }

    /// <summary>Nama toko yang sedang aktif (dari DB).</summary>
    public string StoreName { get; private set; }

    /// <summary>Sub-judul yang tampil di halaman login (dari DB).</summary>
    public string Tagline { get; private set; }

    /// <summary>Dipicu setiap kali nama toko/tagline berubah.</summary>
    public event Action? Changed;

    /// <summary>
    /// Inisialisasi: ambil identitas toko dari DB (memakai cache localStorage
    /// lebih dulu agar UI langsung tampil tanpa menunggu jaringan).
    ///
    /// Idempoten dan aman dipanggil bersamaan dari beberapa komponen: Task-nya
    /// di-cache sehingga semua pemanggil menunggu hasil yang sama.
    /// </summary>
    public Task EnsureInitializedAsync() => _initTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        // 1. Tampilkan cepat dari cache lokal.
        var cached = await _storage.GetAsync(CacheKey);
        if (!string.IsNullOrWhiteSpace(cached))
            ApplyCached(cached);

        // 2. Sumber kebenaran: DB lewat backend.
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
            // Backend tidak terjangkau: tetap pakai nilai cache/appsettings.
        }
    }

    /// <summary>
    /// Menyimpan identitas toko ke DB. Mengembalikan pesan error (null = sukses).
    /// </summary>
    public async Task<string?> SaveAsync(string storeName, string tagline)
    {
        var cleanName = (storeName ?? string.Empty).Trim();
        if (cleanName.Length == 0)
            return "Nama toko tidak boleh kosong.";

        var cleanTagline = (tagline ?? string.Empty).Trim();

        try
        {
            var token = await _storage.GetAsync(AuthService.TokenKey);
            if (string.IsNullOrWhiteSpace(token))
                return "Sesi login tidak ditemukan. Silakan login ulang.";

            using var request = new HttpRequestMessage(HttpMethod.Put, "/api/settings/store")
            {
                Content = JsonContent.Create(new { storeName = cleanName, tagline = cleanTagline })
            };
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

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

    /// <summary>
    /// Inisial nama toko untuk logo (maks. 3 huruf).
    /// Contoh: "Jaya Sakti 2" -> "JS2", "Rapi Teknik" -> "RT".
    /// </summary>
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
            // cache rusak: abaikan, nilai DB akan menggantikan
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
