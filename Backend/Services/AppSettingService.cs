using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Backend.Services;

/// <summary>
/// Implementasi penyimpanan identitas toko di tabel app_setting (key/value).
///
/// Nilai di-cache singkat di memori karena endpoint GET dipanggil setiap kali
/// aplikasi web dimuat; penulisan langsung meng-invalidate cache agar
/// perubahan nama toko langsung terlihat.
/// </summary>
public class AppSettingService : IAppSettingService
{
    public const string StoreNameKey = "store.name";
    public const string TaglineKey = "store.tagline";

    /// <summary>Nilai cadangan bila DB belum punya baris setting.</summary>
    public const string DefaultStoreName = "Jaya Sakti 2";
    public const string DefaultTagline = "Panel Administrasi";

    private const string CacheKey = "app:store";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly rapi_dbContext _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AppSettingService> _logger;

    public AppSettingService(rapi_dbContext db, IMemoryCache cache, ILogger<AppSettingService> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task<StoreInfo> GetStoreAsync()
    {
        if (_cache.TryGetValue(CacheKey, out StoreInfo? cached) && cached != null)
            return cached;

        var rows = await _db.app_setting
            .AsNoTracking()
            .Where(s => s.setting_key == StoreNameKey || s.setting_key == TaglineKey)
            .ToListAsync();

        var name = rows.FirstOrDefault(r => r.setting_key == StoreNameKey);
        var tagline = rows.FirstOrDefault(r => r.setting_key == TaglineKey);

        var info = new StoreInfo
        {
            StoreName = string.IsNullOrWhiteSpace(name?.setting_value) ? DefaultStoreName : name!.setting_value,
            Tagline = string.IsNullOrWhiteSpace(tagline?.setting_value) ? DefaultTagline : tagline!.setting_value,
            UpdatedAt = MaxUpdatedAt(name, tagline)
        };

        _cache.Set(CacheKey, info, CacheDuration);
        return info;
    }

    public async Task<bool> UpdateStoreAsync(string storeName, string tagline)
    {
        var cleanName = (storeName ?? string.Empty).Trim();
        if (cleanName.Length == 0)
            return false;

        var cleanTagline = (tagline ?? string.Empty).Trim();
        if (cleanTagline.Length == 0)
            cleanTagline = DefaultTagline;

        await UpsertAsync(StoreNameKey, Truncate(cleanName, 255));
        await UpsertAsync(TaglineKey, Truncate(cleanTagline, 255));

        // updated_at diurus MySQL (ON UPDATE CURRENT_TIMESTAMP); tandai
        // sebagai tidak berubah agar EF tidak menulis nilai DateTime.MinValue.
        await _db.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation("Identitas toko diperbarui: StoreName={StoreName}", cleanName);
        return true;
    }

    private async Task UpsertAsync(string key, string value)
    {
        var row = await _db.app_setting.FirstOrDefaultAsync(s => s.setting_key == key);

        if (row == null)
        {
            _db.app_setting.Add(new app_setting
            {
                setting_key = key,
                setting_value = value
            });
            return;
        }

        row.setting_value = value;
    }

    private static DateTimeOffset? MaxUpdatedAt(app_setting? a, app_setting? b)
    {
        var candidates = new[] { a?.updated_at, b?.updated_at }
            .Where(d => d.HasValue && d.Value != default)
            .Select(d => d!.Value)
            .ToList();

        if (candidates.Count == 0)
            return null;

        return new DateTimeOffset(candidates.Max(), TimeSpan.Zero);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
