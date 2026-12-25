using System.Data;
using System.Data.Common;
using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Backend.Services;

/// <summary>
/// Implementasi EF Core CRUD master barang: rapi_brg (header),
/// rapi_brg_detail (harga per satuan, 1 harga), rapi_brg_harga_qty (qty break).
/// Perubahan data selalu meng-invalidate cache barang (browse/kategori).
/// </summary>
public class MasterBarangService : IMasterBarangService
{
    private const char GroupSeparator = '\u0001';
    private const string BrowseCachePrefix = "master-barang:browse:";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    // Key cache bersifat lintas request (IMemoryCache singleton), jadi daftar
    // key dilacak secara statis agar InvalidateCache dari request lain efektif.
    private static readonly HashSet<string> TrackedKeys = [];
    private static readonly object TrackedKeysLock = new();

    private readonly rapi_dbContext _db;
    private readonly IBarangService _barangService;
    private readonly ILogger<MasterBarangService> _logger;
    private readonly IMemoryCache _cache;

    public MasterBarangService(
        rapi_dbContext db,
        IBarangService barangService,
        ILogger<MasterBarangService> logger,
        IMemoryCache cache)
    {
        _db = db;
        _barangService = barangService;
        _logger = logger;
        _cache = cache;
    }

    public async Task<PagedResult<MasterBarangDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var cacheKey = $"{BrowseCachePrefix}{keyword.ToLowerInvariant()}:{page}:{pageSize}";

        // GetOrCreateAsync: cache hit langsung kembali; cache miss menjalankan
        // query DB. Hasil browse/pencarian disimpan 5 menit di IMemoryCache.
        var result = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            var baseQuery = _db.rapi_brg.AsNoTracking();
            if (keyword.Length > 0)
            {
                baseQuery = baseQuery.Where(b =>
                    b.nama_brg.Contains(keyword) ||
                    b.kode_brg.Contains(keyword) ||
                    (b.kelompok != null && b.kelompok.Contains(keyword)));
            }

            var totalCount = await baseQuery.CountAsync();

            var items = await baseQuery
                .Include(b => b.rapi_brg_detail)
                .OrderBy(b => b.nama_brg).ThenBy(b => b.kode_brg)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(b => new MasterBarangDto
                {
                    KodeBrg = b.kode_brg,
                    NamaBrg = b.nama_brg,
                    Ukuran = b.ukuran ?? string.Empty,
                    Supplier = b.sup ?? string.Empty,
                    Merk = b.merk ?? string.Empty,
                    Kelompok = b.kelompok ?? string.Empty,
                    Stok = b.stok,
                    TglAwal = b.tgl_awal,
                    StokAwal = b.stok_awal,
                    Dijual = b.dijual ?? 1,
                    Catatan = b.catatan ?? string.Empty,
                    Details = b.rapi_brg_detail
                        .OrderByDescending(d => d.satuan_dasar)
                        .ThenBy(d => d.isi_satuan)
                        .ThenBy(d => d.satuan)
                        .Select(d => new BarangDetailDto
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

            await AttachFotoAsync(items);
            await AttachHargaQtyAsync(items);

            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            lock (TrackedKeysLock)
            {
                TrackedKeys.Add(cacheKey);
            }

            return new PagedResult<MasterBarangDto>
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                Items = items
            };
        });

        return result ?? new PagedResult<MasterBarangDto>
        {
            Page = page,
            PageSize = pageSize
        };
    }

    public void InvalidateCache()
    {
        lock (TrackedKeysLock)
        {
            foreach (var key in TrackedKeys)
                _cache.Remove(key);
            TrackedKeys.Clear();
        }

        _logger.LogInformation("Cache master barang di-invalidate");
    }

        public async Task<List<MasterBarangDto>> GetAllAsync()
    {
        var items = await _db.rapi_brg
            .AsNoTracking()
            .OrderBy(b => b.nama_brg).ThenBy(b => b.kode_brg)
            .Select(b => new MasterBarangDto
            {
                KodeBrg = b.kode_brg,
                NamaBrg = b.nama_brg,
                Ukuran = b.ukuran ?? string.Empty,
                Supplier = b.sup ?? string.Empty,
                Merk = b.merk ?? string.Empty,
                Kelompok = b.kelompok ?? string.Empty,
                Stok = b.stok,
                TglAwal = b.tgl_awal,
                StokAwal = b.stok_awal,
                Dijual = b.dijual ?? 1,
                Catatan = b.catatan ?? string.Empty,
                Details = b.rapi_brg_detail
                    .OrderByDescending(d => d.satuan_dasar)
                    .ThenBy(d => d.isi_satuan)
                    .ThenBy(d => d.satuan)
                    .Select(d => new BarangDetailDto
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
        return items;
    }

    public async Task<MasterBarangDto?> GetByKodeAsync(string kode)
    {
        var key = kode?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return null;

        var dto = await _db.rapi_brg
            .AsNoTracking()
            .Where(b => b.kode_brg == key)
            .Select(b => new MasterBarangDto
            {
                KodeBrg = b.kode_brg,
                NamaBrg = b.nama_brg,
                Ukuran = b.ukuran ?? string.Empty,
                Supplier = b.sup ?? string.Empty,
                Merk = b.merk ?? string.Empty,
                Kelompok = b.kelompok ?? string.Empty,
                Stok = b.stok,
                TglAwal = b.tgl_awal,
                StokAwal = b.stok_awal,
                Dijual = b.dijual ?? 1,
                Catatan = b.catatan ?? string.Empty,
                Details = b.rapi_brg_detail
                    .OrderByDescending(d => d.satuan_dasar)
                    .ThenBy(d => d.isi_satuan)
                    .ThenBy(d => d.satuan)
                    .Select(d => new BarangDetailDto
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
            .FirstOrDefaultAsync();

        if (dto == null)
            return null;

        await AttachFotoAsync([dto]);
        await AttachHargaQtyAsync([dto]);
        return dto;
    }

    public async Task<MasterBarangSaveResult> CreateAsync(MasterBarangRequest request)
    {
        var validationError = MasterBarangValidator.Validate(request, isUpdate: false);
        if (validationError != null)
            return MasterBarangSaveResult.Validation(validationError);

        var kode = request.KodeBrg.Trim();

        var exists = await _db.rapi_brg.AnyAsync(b => b.kode_brg == kode);
        if (exists)
            return MasterBarangSaveResult.Conflict($"Kode barang '{kode}' sudah dipakai barang lain.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        var brg = new rapi_brg { kode_brg = kode };
        ApplyHeader(brg, request);
        _db.rapi_brg.Add(brg);

        foreach (var d in request.Details)
            _db.rapi_brg_detail.Add(BuildDetail(kode, d));

        foreach (var q in BuildQtyRows(kode, request.Details))
            _db.rapi_brg_harga_qty.Add(q);

        try
        {
            await _db.SaveChangesAsync();
            await SaveFotoAsync(kode, NormalizeFotoBase64(request.Foto));
            await tx.CommitAsync();
        }
        catch (Exception ex) when (IsDuplicateKey(ex))
        {
            return MasterBarangSaveResult.Conflict($"Kode barang '{kode}' sudah dipakai barang lain.");
        }

        InvalidateCache();
        _barangService.InvalidateCache();
        _logger.LogInformation("Master barang dibuat: {KodeBrg}", kode);
        return MasterBarangSaveResult.Ok();
    }

    public async Task<MasterBarangSaveResult> UpdateAsync(string kode, MasterBarangRequest request)
    {
        var validationError = MasterBarangValidator.Validate(request, isUpdate: true);
        if (validationError != null)
            return MasterBarangSaveResult.Validation(validationError);

        var key = kode.Trim();
        var bodyKode = request.KodeBrg.Trim();

        if (!string.Equals(key, bodyKode, StringComparison.OrdinalIgnoreCase))
            return MasterBarangSaveResult.Validation("Kode barang pada URL dan body tidak sama.");

        var brg = await _db.rapi_brg
            .Include(b => b.rapi_brg_detail)
            .Include(b => b.rapi_brg_harga_qty)
            .FirstOrDefaultAsync(b => b.kode_brg == key);

        if (brg == null)
            return MasterBarangSaveResult.NotFound($"Barang '{key}' tidak ditemukan.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        ApplyHeader(brg, request);
        var fotoBase64 = NormalizeFotoBase64(request.Foto);

        // Anak-anak dihapus lewat change tracker (bukan ExecuteDeleteAsync) supaya
        // tidak ada entitas ter-track yang sudah hilang di DB. SaveChanges dipisah
        // agar DELETE dijalankan sebelum INSERT (unique key kode_brg+satuan+min_qty).
        _db.rapi_brg_harga_qty.RemoveRange(brg.rapi_brg_harga_qty);
        _db.rapi_brg_detail.RemoveRange(brg.rapi_brg_detail);
        await _db.SaveChangesAsync();

        foreach (var d in request.Details)
            _db.rapi_brg_detail.Add(BuildDetail(key, d));

        foreach (var q in BuildQtyRows(key, request.Details))
            _db.rapi_brg_harga_qty.Add(q);

        await _db.SaveChangesAsync();
        await SaveFotoAsync(key, fotoBase64);
        await tx.CommitAsync();

        InvalidateCache();
        _barangService.InvalidateCache();
        _logger.LogInformation("Master barang diubah: {KodeBrg}", key);
        return MasterBarangSaveResult.Ok();
    }

    public async Task<MasterBarangSaveResult> DeleteAsync(string kode)
    {
        var key = kode.Trim();

        var brg = await _db.rapi_brg
            .Include(b => b.rapi_brg_detail)
            .Include(b => b.rapi_brg_harga_qty)
            .FirstOrDefaultAsync(b => b.kode_brg == key);

        if (brg == null)
            return MasterBarangSaveResult.NotFound($"Barang '{key}' tidak ditemukan.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        _db.rapi_brg_harga_qty.RemoveRange(brg.rapi_brg_harga_qty);
        _db.rapi_brg_detail.RemoveRange(brg.rapi_brg_detail);
        _db.rapi_brg.Remove(brg);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        InvalidateCache();
        _barangService.InvalidateCache();
        _logger.LogInformation("Master barang dihapus: {KodeBrg}", key);
        return MasterBarangSaveResult.Ok();
    }

    public async Task<MasterBarangImportResult> ImportAsync(Stream xlsxStream)
    {
        var result = new MasterBarangImportResult();
        var parsed = MasterBarangExcel.Parse(xlsxStream);

        if (!string.IsNullOrEmpty(parsed.TemplateError))
        {
            result.Errors.Add(new MasterBarangImportError { Message = parsed.TemplateError });
            return result;
        }

        result.TotalBarang = parsed.Entries.Count;

        foreach (var entry in parsed.Entries)
        {
            var kode = entry.Request.KodeBrg?.Trim() ?? string.Empty;
            entry.Request.KodeBrg = kode;

            if (entry.Errors.Count > 0)
            {
                foreach (var error in entry.Errors)
                    result.Errors.Add(new MasterBarangImportError { Row = entry.FirstRow, KodeBrg = kode, Message = error });
                continue;
            }

            var (save, created) = await UpsertAsync(entry.Request);
            if (save.Status == MasterBarangSaveStatus.Ok)
            {
                if (created)
                    result.Created++;
                else
                    result.Updated++;
            }
            else
            {
                result.Errors.Add(new MasterBarangImportError { Row = entry.FirstRow, KodeBrg = kode, Message = save.Error });
            }
        }

        if (result.Created > 0 || result.Updated > 0)
            _logger.LogInformation("Import master barang selesai: total={Total}, dibuat={Created}, diubah={Updated}, gagal={Failed}",
                result.TotalBarang, result.Created, result.Updated, result.Errors.Count);

        return result;
    }

    /// <summary>
    /// Upsert satu barang hasil import: kode yang sudah ada diperbarui lebih
    /// dulu, kode yang belum ada ditambah. Foto dan kolom legacy (PL/SP/B1/B2/
    /// B3/EC) yang tidak ada di template dipertahankan dari data lama.
    /// </summary>
    private async Task<(MasterBarangSaveResult Result, bool Created)> UpsertAsync(MasterBarangRequest request)
    {
        var kode = request.KodeBrg.Trim();
        var existing = await GetByKodeAsync(kode);

        if (existing != null)
        {
            PreserveLegacyFields(request, existing);
            request.Foto = existing.Foto;

            var update = await UpdateAsync(existing.KodeBrg, request);
            if (update.Status != MasterBarangSaveStatus.NotFound)
                return (update, false);

            // Barang terhapus di antara lookup dan update: lanjut insert.
        }

        var create = await CreateAsync(request);
        if (create.Status == MasterBarangSaveStatus.Conflict)
        {
            // Barang dibuat bersamaan oleh proses lain: coba update lagi.
            var raced = await GetByKodeAsync(kode);
            if (raced != null)
            {
                PreserveLegacyFields(request, raced);
                request.Foto = raced.Foto;
                return (await UpdateAsync(raced.KodeBrg, request), false);
            }
        }

        return (create, true);
    }

    /// <summary>
    /// Template Excel tidak memuat kolom legacy per satuan. Salin nilai lama
    /// untuk satuan yang sama agar tidak hilang saat import melakukan update.
    /// </summary>
    private static void PreserveLegacyFields(MasterBarangRequest request, MasterBarangDto existing)
    {
        if (existing.Details.Count == 0)
            return;

        var bySatuan = new Dictionary<string, BarangDetailDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in existing.Details)
            bySatuan[d.Satuan.Trim()] = d;

        foreach (var d in request.Details)
        {
            if (!bySatuan.TryGetValue(d.Satuan.Trim(), out var old))
                continue;

            d.PL = old.PL;
            d.Sp = old.Sp;
            d.B1 = old.B1;
            d.B2 = old.B2;
            d.B3 = old.B3;
            d.Ec = old.Ec;
        }
    }

    /// <summary>
    /// Mengisi HargaQty tiap detail dari tabel rapi_brg_harga_qty.
    /// Query terpisah lalu digroup karena koleksi bersarang di proyeksi EF
    /// belum reliable di provider Pomelo untuk pola ini.
    /// </summary>
    private async Task AttachHargaQtyAsync(List<MasterBarangDto> items)
    {
        if (items.Count == 0)
            return;

        var kodeList = items.Select(i => i.KodeBrg).Distinct().ToList();

        var qtyRows = await _db.rapi_brg_harga_qty
            .AsNoTracking()
            .Where(q => kodeList.Contains(q.kode_brg))
            .OrderBy(q => q.min_qty)
            .Select(q => new
            {
                Kode = q.kode_brg,
                q.satuan,
                q.min_qty,
                q.harga1,
                q.keterangan
            })
            .ToListAsync();

        if (qtyRows.Count == 0)
            return;

        var lookup = qtyRows
            .GroupBy(q => (NormalizeKey(q.Kode), NormalizeKey(q.satuan)))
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
            var kodeKey = NormalizeKey(item.KodeBrg);
            foreach (var detail in item.Details)
            {
                if (lookup.TryGetValue((kodeKey, NormalizeKey(detail.Satuan)), out var rows))
                    detail.HargaQty = rows;
            }
        }
    }

    private static string NormalizeKey(string? value) => (value ?? string.Empty).ToUpperInvariant();

    private static void ApplyHeader(rapi_brg brg, MasterBarangRequest request)
    {
        brg.nama_brg = NormalizeText(request.NamaBrg, 255);
        brg.ukuran = NormalizeText(request.Ukuran, 255);
        brg.sup = NormalizeText(request.Supplier, 255);
        brg.merk = NormalizeText(request.Merk, 255);
        brg.kelompok = NormalizeText(request.Kelompok, 255);
        brg.stok = request.Stok;
        brg.tgl_awal = request.TglAwal;
        brg.stok_awal = request.StokAwal;
        brg.dijual = request.Dijual == 0 ? (sbyte)0 : (sbyte)1;
        // Kolom legacy harga_default: hanya ada 1 harga, selalu pakai level 1.
        brg.harga_default = 1;
        brg.catatan = NormalizeText(request.Catatan, 1000);
    }

    /// <summary>
    /// Membaca foto (Base64) lewat SQL karena kolom rapi_brg.foto bisa
    /// longblob maupun longtext. TO_BASE64 bekerja untuk kedua tipe.
    /// </summary>
    private async Task AttachFotoAsync(List<MasterBarangDto> items)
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

    /// <summary>Simpan/hapus foto lewat SQL FROM_BASE64 (aman untuk longblob/longtext).</summary>
    private async Task SaveFotoAsync(string kode, string? fotoBase64)
    {
        if (fotoBase64 == null)
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE rapi_brg SET foto = NULL WHERE kode_brg = {kode}");
        else
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE rapi_brg SET foto = FROM_BASE64({fotoBase64}) WHERE kode_brg = {kode}");
    }

    private static string? NormalizeFotoBase64(string? foto)
    {
        if (string.IsNullOrWhiteSpace(foto)) return null;
        var value = foto.Trim();
        var comma = value.IndexOf(',');
        if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
            value = value[(comma + 1)..];

        try
        {
            var bytes = Convert.FromBase64String(value);
            return Convert.ToBase64String(bytes);
        }
        catch (FormatException) { return null; }
    }

    private static rapi_brg_detail BuildDetail(string kode, MasterBarangDetailRequest d) => new()
    {
        kode_brg = kode,
        satuan = d.Satuan.Trim(),
        isi_satuan = d.IsiSatuan,
        satuan_dasar = d.SatuanDasar == 1 ? (sbyte)1 : (sbyte)0,
        hpp = RoundLegacy(d.Hpp),
        p_l = RoundLegacy(d.PL),
        sp = RoundLegacy(d.Sp),
        b1 = RoundLegacy(d.B1),
        b2 = RoundLegacy(d.B2),
        b3 = RoundLegacy(d.B3),
        ec = RoundLegacy(d.Ec),
        harga1 = RoundPrice(d.Harga),
        harga2 = RoundPrice(d.Harga2),
        harga3 = RoundPrice(d.Harga3),
        pakai_harga_qty = d.PakaiHargaQty == 1 ? (sbyte)1 : (sbyte)0
    };

    private static List<rapi_brg_harga_qty> BuildQtyRows(string kode, List<MasterBarangDetailRequest> details)
    {
        var rows = new List<rapi_brg_harga_qty>();

        foreach (var d in details)
        {
            if (d.PakaiHargaQty != 1 || d.HargaQty == null)
                continue;

            foreach (var q in d.HargaQty
                .OrderBy(q => q.MinQty)
                .ThenBy(q => q.MinQty))
            {
                rows.Add(new rapi_brg_harga_qty
                {
                    kode_brg = kode,
                    satuan = d.Satuan.Trim(),
                    min_qty = q.MinQty,
                    harga1 = RoundPrice(q.Harga),
                    keterangan = NormalizeText(q.Keterangan, 255)
                });
            }
        }

        return rows;
    }

    /// <summary>Decimal(20,2): 2 angka desimal, AwayFromZero.</summary>
    private static decimal? RoundPrice(decimal? value) =>
        value == null ? null : Math.Round(value.Value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Kolom legacy decimal(20,0): bulat, AwayFromZero.</summary>
    private static decimal? RoundLegacy(decimal? value) =>
        value == null ? null : Math.Round(value.Value, 0, MidpointRounding.AwayFromZero);

    /// <summary>Teks kosong disimpan "-" (default DB); "-" dibaca kembali kosong.</summary>
    private static string NormalizeText(string? text, int max)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed == "-")
            return "-";

        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    private static string TextOrEmpty(string? text) =>
        string.IsNullOrWhiteSpace(text) || text == "-" ? string.Empty : text;

    private static bool IsDuplicateKey(Exception ex)
    {
        for (var exOrNull = ex; exOrNull != null; exOrNull = exOrNull.InnerException)
        {
            var msg = exOrNull.Message;
            if (msg.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("1062", StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
