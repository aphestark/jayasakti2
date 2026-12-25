using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Data;

namespace Backend.Services;

/// <summary>
/// Implementasi service barang dengan Entity Framework.
/// Hasil browse/kategori di-cache di memory agar request yang sama
/// (mis. pemuatan semua halaman oleh aplikasi) tidak mengulang query DB.
/// </summary>
public class BarangService : IBarangService
{
    private const string CategoriesCacheKey = "barang:categories";
    private const string BrowseCachePrefix = "barang:browse:";
    private const string SearchCachePrefix = "barang:search:";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    // Melacak semua key yang pernah dipakai agar InvalidateCache bisa
    // menghapusnya secara presisi tanpa menyentuh cache service lain.
    private readonly HashSet<string> _trackedKeys = [];

    private readonly rapi_dbContext _db;
    private readonly ILogger<BarangService> _logger;
    private readonly IMemoryCache _cache;

    public BarangService(rapi_dbContext db, ILogger<BarangService> logger, IMemoryCache cache)
    {
        _db = db;
        _logger = logger;
        _cache = cache;
    }

    public async Task<List<BarangSearchResult>> SearchByNameAsync(string keyword, int maxResults = 50)
    {
        _logger.LogInformation("Searching barang with keyword: {Keyword}, maxResults: {MaxResults}", keyword, maxResults);

        if (string.IsNullOrWhiteSpace(keyword))
        {
            _logger.LogWarning("Search keyword is empty");
            return new List<BarangSearchResult>();
        }

        var cacheKey = $"{SearchCachePrefix}{keyword.Trim().ToLowerInvariant()}:{maxResults}";

        var results = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            lock (_trackedKeys)
            {
                _trackedKeys.Add(cacheKey);
            }

            var rows = await _db.rapi_brg
            .Include(b => b.rapi_brg_detail)
            .Where(b => b.nama_brg.Contains(keyword))
            .OrderBy(b => b.nama_brg)
            .Take(maxResults)
            .Select(b => new BarangSearchResult
            {
                KodeBrg = b.kode_brg,
                NamaBrg = b.nama_brg,
                Ukuran = b.ukuran ?? string.Empty,
                Merk = b.merk ?? string.Empty,
                Kelompok = b.kelompok ?? string.Empty,
                Supplier = b.sup ?? string.Empty,
                Stok = b.stok,
                Catatan = b.catatan ?? string.Empty,
                Details = b.rapi_brg_detail.Select(d => new BarangDetailDto
                {
                    Id = d.id,
                    Satuan = d.satuan,
                    IsiSatuan = d.isi_satuan,
                    SatuanDasar = d.satuan_dasar,
                    Hpp = d.hpp,
                    PL = d.p_l,
                    Sp = d.sp,
                    B1 = d.b1,
                    B2 = d.b2,
                    B3 = d.b3,
                    Ec = d.ec,
                    Harga = d.harga1 ?? d.harga2 ?? d.harga3,
                    Harga2 = d.harga2,
                    Harga3 = d.harga3,
                    PakaiHargaQty = d.pakai_harga_qty
                }).ToList()
            })
            .AsNoTracking()
            .ToListAsync();

            await AttachHargaQtyAsync(rows);
            await AttachFotoAsync(rows);
            return rows;
        });

        var found = results ?? new List<BarangSearchResult>();
        _logger.LogInformation("Found {Count} barang(s) for keyword: {Keyword}", found.Count, keyword);
        return found;
    }

    public async Task<PagedResult<BarangSearchResult>> BrowseAsync(int page = 1, int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var cacheKey = $"{BrowseCachePrefix}{page}:{pageSize}";

        // GetOrCreateAsync: cache hit langsung kembali; cache miss menjalankan
        // factory query DB. Untuk key yang sama, IMemoryCache menjamin hanya
        // satu factory yang berjalan (mencegah duplikasi query saat expiry).
        var result = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            _logger.LogInformation("Browsing barang page={Page}, pageSize={PageSize}", page, pageSize);

            var baseQuery = _db.rapi_brg
                .OrderBy(b => b.nama_brg)
                .AsNoTracking();

            var totalCount = await baseQuery.CountAsync();

            var items = await baseQuery
                .Include(b => b.rapi_brg_detail)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(b => new BarangSearchResult
                {
                    KodeBrg = b.kode_brg,
                    NamaBrg = b.nama_brg,
                    Ukuran = b.ukuran ?? string.Empty,
                    Merk = b.merk ?? string.Empty,
                    Kelompok = b.kelompok ?? string.Empty,
                    Supplier = b.sup ?? string.Empty,
                    Stok = b.stok,
                    Catatan = b.catatan ?? string.Empty,
                        Details = b.rapi_brg_detail.Select(d => new BarangDetailDto
                    {
                        Id = d.id,
                        Satuan = d.satuan,
                        IsiSatuan = d.isi_satuan,
                        SatuanDasar = d.satuan_dasar,
                        Hpp = d.hpp,
                        PL = d.p_l,
                        Sp = d.sp,
                        B1 = d.b1,
                        B2 = d.b2,
                        B3 = d.b3,
                        Ec = d.ec,
                        Harga = d.harga1 ?? d.harga2 ?? d.harga3,
                        Harga2 = d.harga2,
                        Harga3 = d.harga3,
                        PakaiHargaQty = d.pakai_harga_qty
                    }).ToList()
                })
                .ToListAsync();

            await AttachHargaQtyAsync(items);
            await AttachFotoAsync(items);

            _logger.LogInformation("Browsing returned {Count} items (total: {TotalCount})", items.Count, totalCount);

            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            lock (_trackedKeys)
            {
                _trackedKeys.Add(cacheKey);
            }
            return new PagedResult<BarangSearchResult>
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                Items = items
            };
        });

        return result ?? new PagedResult<BarangSearchResult>
        {
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<List<CategoryResult>> GetCategoriesAsync()
    {
        // GetOrCreateAsync: cache hit langsung kembali; cache miss menjalankan
        // factory query DB. Untuk key yang sama, IMemoryCache menjamin hanya
        // satu factory yang berjalan (mencegah duplikasi query saat expiry).
        var categories = await _cache.GetOrCreateAsync(CategoriesCacheKey, async entry =>
        {
            _logger.LogInformation("Fetching distinct categories (kelompok) from barang");

            var list = await _db.rapi_brg
                .Where(b => b.kelompok != null && b.kelompok != string.Empty && b.kelompok != "-")
                .GroupBy(b => b.kelompok!)
                .OrderBy(g => g.Key)
                .Select(g => new CategoryResult { Name = g.Key })
                .AsNoTracking()
                .ToListAsync();

            _logger.LogInformation("Found {Count} categories", list.Count);

            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            lock (_trackedKeys)
            {
                _trackedKeys.Add(CategoriesCacheKey);
            }
            return list;
        });

        return categories ?? [];
    }

    /// <summary>
    /// Mengisi <see cref="BarangDetailDto.HargaQty"/> dari tabel rapi_brg_harga_qty.
    /// Diambil dengan query terpisah (bukan nested collection di proyeksi EF)
    /// karena Pomelo MySQL belum bisa menerjemahkan OUTER APPLY bersarang.
    /// </summary>
    private async Task AttachHargaQtyAsync(List<BarangSearchResult> items)
    {
        if (items.Count == 0)
            return;

        var kodeList = items.Select(i => i.KodeBrg).Distinct().ToList();

        var hargaQty = await _db.rapi_brg_harga_qty
            .Where(q => kodeList.Contains(q.kode_brg))
            .OrderBy(q => q.min_qty)
            .Select(q => new
            {
                q.kode_brg,
                q.satuan,
                q.min_qty,
                q.harga1,
                q.keterangan
            })
            .AsNoTracking()
            .ToListAsync();

        if (hargaQty.Count == 0)
            return;

        var lookup = hargaQty
            .GroupBy(q => (q.kode_brg, q.satuan ?? string.Empty))
            .ToDictionary(
                g => g.Key,
                g => g.Select(q => new BarangHargaQtyDto
                {
                    MinQty = q.min_qty,
                    Harga = q.harga1,
                    Keterangan = q.keterangan ?? string.Empty
                }).ToList());

        foreach (var item in items)
        {
            foreach (var detail in item.Details)
            {
                if (lookup.TryGetValue((item.KodeBrg, detail.Satuan ?? string.Empty), out var rows))
                    detail.HargaQty = rows;
            }
        }
    }

    /// <summary>
    /// Membaca foto (Base64) lewat SQL karena kolom rapi_brg.foto bisa
    /// longblob maupun longtext dan tidak dipetakan ke entity EF.
    /// TO_BASE64 bekerja untuk kedua tipe (pola sama seperti MasterBarangService).
    /// </summary>
    private async Task AttachFotoAsync(List<BarangSearchResult> items)
    {
        if (items.Count == 0)
            return;

        var kodes = items.Select(i => i.KodeBrg).Distinct().ToList();
        var conn = _db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose)
            await conn.OpenAsync();

        try
        {
            await using var cmd = conn.CreateCommand();
            var names = new List<string>();
            for (var i = 0; i < kodes.Count; i++)
            {
                var name = $"@k{i}";
                names.Add(name);
                var p = cmd.CreateParameter();
                p.ParameterName = name;
                p.Value = kodes[i];
                cmd.Parameters.Add(p);
            }

            cmd.CommandText =
                "SELECT kode_brg, TO_BASE64(foto) FROM rapi_brg " +
                $"WHERE foto IS NOT NULL AND kode_brg IN ({string.Join(", ", names)})";

            await using var reader = await cmd.ExecuteReaderAsync();
            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (await reader.ReadAsync())
            {
                if (await reader.IsDBNullAsync(1))
                    continue;
                lookup[reader.GetString(0)] = reader.GetString(1);
            }

            foreach (var item in items)
            {
                if (lookup.TryGetValue(item.KodeBrg, out var base64))
                    item.Foto = base64;
            }
        }
        finally
        {
            if (shouldClose)
                await conn.CloseAsync();
        }
    }

    public void InvalidateCache()
    {
        // Hapus semua key yang pernah di-set oleh service ini secara presisi.
        lock (_trackedKeys)
        {
            foreach (var key in _trackedKeys)
            {
                _cache.Remove(key);
            }
            _trackedKeys.Clear();
        }

        _logger.LogInformation("Barang cache invalidated (categories + browse + search)");
    }
}
