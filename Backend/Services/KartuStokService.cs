using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi EF Core CRUD kartu stok pada tabel kartustok.
/// </summary>
public class KartuStokService : IKartuStokService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<KartuStokService> _logger;

    public KartuStokService(rapi_dbContext db, ILogger<KartuStokService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<KartuStokDto>> BrowseAsync(string? search, int page, int pageSize, string? kode = null)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.kartustok.AsNoTracking();

        if (keyword.Length > 0)
        {
            query = query.Where(k =>
                k.noreferensi.Contains(keyword) ||
                k.kode_brg.Contains(keyword));
        }

        var kodeFilter = kode?.Trim() ?? string.Empty;
        if (kodeFilter.Length > 0)
            query = query.Where(k => k.kode_brg == kodeFilter);

        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderBy(k => k.tgl).ThenBy(k => k.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<KartuStokDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = rows.Select(MapToDto).ToList()
        };
    }

    public async Task<KartuStokDto?> GetByIdAsync(long id)
    {
        if (id <= 0)
            return null;

        var row = await _db.kartustok
            .AsNoTracking()
            .FirstOrDefaultAsync(k => k.Id == id);

        return row == null ? null : MapToDto(row);
    }

    public async Task<KartuStokSaveResult> CreateAsync(KartuStokRequest request)
    {
        var validationError = KartuStokValidator.Validate(request);
        if (validationError != null)
            return KartuStokSaveResult.Validation(validationError);

        var row = new kartustok
        {
            tgl = request.Tgl ?? DateTime.Now
        };
        ApplyFields(row, request);

        _db.kartustok.Add(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menambah kartu stok {Referensi}", request.NoReferensi);
            return KartuStokSaveResult.Failed("Gagal menyimpan kartu stok.");
        }

        _logger.LogInformation("Kartu stok dibuat: {Id} ({Referensi})", row.Id, row.noreferensi);
        return KartuStokSaveResult.Ok();
    }

    public async Task<KartuStokSaveResult> UpdateAsync(long id, KartuStokRequest request)
    {
        var validationError = KartuStokValidator.Validate(request);
        if (validationError != null)
            return KartuStokSaveResult.Validation(validationError);

        if (id <= 0)
            return KartuStokSaveResult.Validation("Id kartu stok tidak boleh kosong.");

        var row = await _db.kartustok.FirstOrDefaultAsync(k => k.Id == id);
        if (row == null)
            return KartuStokSaveResult.NotFound($"Kartu stok dengan id '{id}' tidak ditemukan.");

        if (request.Tgl.HasValue)
            row.tgl = request.Tgl.Value;
        ApplyFields(row, request);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal mengubah kartu stok {Id}", id);
            return KartuStokSaveResult.Failed("Gagal menyimpan kartu stok.");
        }

        _logger.LogInformation("Kartu stok diubah: {Id}", id);
        return KartuStokSaveResult.Ok();
    }

    public async Task<KartuStokSaveResult> DeleteAsync(long id)
    {
        if (id <= 0)
            return KartuStokSaveResult.Validation("Id kartu stok tidak boleh kosong.");

        var row = await _db.kartustok.FirstOrDefaultAsync(k => k.Id == id);
        if (row == null)
            return KartuStokSaveResult.NotFound($"Kartu stok dengan id '{id}' tidak ditemukan.");

        _db.kartustok.Remove(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menghapus kartu stok {Id}", id);
            return KartuStokSaveResult.Failed("Gagal menghapus kartu stok.");
        }

        _logger.LogInformation("Kartu stok dihapus: {Id}", id);
        return KartuStokSaveResult.Ok();
    }

    private static void ApplyFields(kartustok row, KartuStokRequest request)
    {
        row.noreferensi = request.NoReferensi.Trim();
        row.kode_brg = request.KodeBrg.Trim();
        row.masuk = request.Masuk;
        row.keluar = request.Keluar;
        row.sisa_stok = request.SisaStok;
    }

    private static KartuStokDto MapToDto(kartustok row) => new()
    {
        Id = row.Id,
        Tgl = row.tgl,
        NoReferensi = row.noreferensi ?? string.Empty,
        KodeBrg = row.kode_brg ?? string.Empty,
        Masuk = row.masuk,
        Keluar = row.keluar,
        SisaStok = row.sisa_stok
    };
}
