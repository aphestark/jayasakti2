using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi EF Core CRUD master supplier pada tabel rapi_supplier.
/// </summary>
public class SupplierService : ISupplierService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<SupplierService> _logger;

    public SupplierService(rapi_dbContext db, ILogger<SupplierService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<SupplierDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.rapi_supplier.AsNoTracking();

        if (keyword.Length > 0)
        {
            query = query.Where(s =>
                (s.supplier != null && s.supplier.Contains(keyword)) ||
                s.id_supplier.Contains(keyword) ||
                (s.kota != null && s.kota.Contains(keyword)) ||
                (s.no_hp != null && s.no_hp.Contains(keyword)));
        }

        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderBy(s => s.supplier).ThenBy(s => s.id_supplier)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<SupplierDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = rows.Select(MapToDto).ToList()
        };
    }

    public async Task<SupplierDto?> GetByIdAsync(string idSupplier)
    {
        var key = idSupplier?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return null;

        var row = await _db.rapi_supplier
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.id_supplier == key);

        return row == null ? null : MapToDto(row);
    }

    public async Task<SupplierSaveResult> CreateAsync(SupplierRequest request)
    {
        var validationError = SupplierValidator.Validate(request, isUpdate: false);
        if (validationError != null)
            return SupplierSaveResult.Validation(validationError);

        var suppliedId = request.IdSupplier?.Trim() ?? string.Empty;
        var autoGenerate = suppliedId.Length == 0;

        // Kode otomatis: S + nomor urut 5 digit (mis. S00003). Diulang maks.
        // 3x bila kode bentrok karena dua tambah bersamaan.
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var id = autoGenerate ? await GenerateNextIdAsync() : suppliedId;

            if (!autoGenerate)
            {
                var exists = await _db.rapi_supplier.AnyAsync(s => s.id_supplier == id);
                if (exists)
                    return SupplierSaveResult.Conflict($"Kode supplier '{id}' sudah dipakai supplier lain.");
            }

            var row = new rapi_supplier { id_supplier = id };
            ApplyFields(row, request);
            _db.rapi_supplier.Add(row);

            try
            {
                await _db.SaveChangesAsync();
                _logger.LogInformation("Supplier dibuat: {IdSupplier}", id);
                return SupplierSaveResult.Ok(id);
            }
            catch (DbUpdateException ex)
            {
                _db.Entry(row).State = EntityState.Detached;
                if (autoGenerate && attempt < 3)
                {
                    _logger.LogWarning(ex, "Kode otomatis {IdSupplier} bentrok, coba nomor berikutnya", id);
                    continue;
                }
                _logger.LogError(ex, "Gagal menambah supplier {IdSupplier}", id);
                return SupplierSaveResult.Failed("Gagal menyimpan supplier.");
            }
        }

        return SupplierSaveResult.Failed("Gagal membuat kode supplier otomatis.");
    }

    /// <summary>
    /// Membuat kode supplier berikutnya: "S" + nomor urut 5 digit, satu lebih
    /// besar dari nomor terbesar yang sudah ada (mis. S00002 -> S00003).
    /// Kode yang tidak berformat S + angka diabaikan untuk hitungan nomor.
    /// </summary>
    private async Task<string> GenerateNextIdAsync()
    {
        var ids = await _db.rapi_supplier.AsNoTracking().Select(s => s.id_supplier).ToListAsync();
        var max = 0;
        foreach (var id in ids)
        {
            if (id == null || id.Length < 2 || (id[0] != 'S' && id[0] != 's'))
                continue;
            if (int.TryParse(id.Substring(1), out var number) && number > max)
                max = number;
        }
        return $"S{max + 1:D5}";
    }

    public async Task<SupplierSaveResult> UpdateAsync(string idSupplier, SupplierRequest request)
    {
        var validationError = SupplierValidator.Validate(request, isUpdate: true);
        if (validationError != null)
            return SupplierSaveResult.Validation(validationError);

        var key = idSupplier?.Trim() ?? string.Empty;
        var bodyId = request.IdSupplier.Trim();

        if (!string.Equals(key, bodyId, StringComparison.OrdinalIgnoreCase))
            return SupplierSaveResult.Validation("Kode supplier pada URL dan body tidak sama.");

        var row = await _db.rapi_supplier.FirstOrDefaultAsync(s => s.id_supplier == key);
        if (row == null)
            return SupplierSaveResult.NotFound($"Supplier '{key}' tidak ditemukan.");

        ApplyFields(row, request);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal mengubah supplier {IdSupplier}", key);
            return SupplierSaveResult.Failed("Gagal menyimpan supplier.");
        }

        _logger.LogInformation("Supplier diubah: {IdSupplier}", key);
        return SupplierSaveResult.Ok();
    }

    public async Task<SupplierSaveResult> DeleteAsync(string idSupplier)
    {
        var key = idSupplier?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return SupplierSaveResult.Validation("Kode supplier tidak boleh kosong.");

        var row = await _db.rapi_supplier.FirstOrDefaultAsync(s => s.id_supplier == key);
        if (row == null)
            return SupplierSaveResult.NotFound($"Supplier '{key}' tidak ditemukan.");

        _db.rapi_supplier.Remove(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menghapus supplier {IdSupplier}", key);
            return SupplierSaveResult.Failed("Gagal menghapus supplier.");
        }

        _logger.LogInformation("Supplier dihapus: {IdSupplier}", key);
        return SupplierSaveResult.Ok();
    }

    private static void ApplyFields(rapi_supplier row, SupplierRequest request)
    {
        row.supplier = Clean(request.Supplier);
        row.no_hp = Clean(request.NoHp);
        row.alamat = Clean(request.Alamat);
        row.kota = Clean(request.Kota);
        row.norek = Clean(request.Norek);
        row.bank = Clean(request.Bank);
        row.atasnama = Clean(request.AtasNama);
        row.tampil = request.Tampil == 0 ? 0 : 1;
    }

    private static SupplierDto MapToDto(rapi_supplier row) => new()
    {
        IdSupplier = row.id_supplier,
        Supplier = row.supplier ?? string.Empty,
        NoHp = row.no_hp ?? string.Empty,
        Alamat = row.alamat ?? string.Empty,
        Kota = row.kota ?? string.Empty,
        Norek = row.norek ?? string.Empty,
        Bank = row.bank ?? string.Empty,
        AtasNama = row.atasnama ?? string.Empty,
        Tampil = (sbyte)(row.tampil == 0 ? 0 : 1)
    };

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;
}
