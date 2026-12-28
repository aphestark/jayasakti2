using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi EF Core CRUD master jenis bayar pada tabel jenis_bayar
/// (kolom: id, create_time, name, photo).
/// </summary>
public class JenisBayarService : IJenisBayarService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<JenisBayarService> _logger;

    public JenisBayarService(rapi_dbContext db, ILogger<JenisBayarService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<JenisBayarDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.jenis_bayar.AsNoTracking();

        if (keyword.Length > 0)
        {
            query = query.Where(j =>
                j.name != null && j.name.Contains(keyword));
        }

        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderBy(j => j.name).ThenBy(j => j.id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<JenisBayarDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = rows.Select(MapToDto).ToList()
        };
    }

    public async Task<JenisBayarDto?> GetByIdAsync(int id)
    {
        if (id <= 0)
            return null;

        var row = await _db.jenis_bayar
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.id == id);

        return row == null ? null : MapToDto(row);
    }

    public async Task<JenisBayarSaveResult> CreateAsync(JenisBayarRequest request)
    {
        var validationError = JenisBayarValidator.Validate(request);
        if (validationError != null)
            return JenisBayarSaveResult.Validation(validationError);

        var row = new jenis_bayar
        {
            create_time = DateTime.Now
        };
        ApplyFields(row, request);

        _db.jenis_bayar.Add(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menambah jenis bayar {Nama}", request.Nama);
            return JenisBayarSaveResult.Failed("Gagal menyimpan jenis bayar.");
        }

        _logger.LogInformation("Jenis bayar dibuat: {Id} ({Nama})", row.id, row.name);
        return JenisBayarSaveResult.Ok();
    }

    public async Task<JenisBayarSaveResult> UpdateAsync(int id, JenisBayarRequest request)
    {
        var validationError = JenisBayarValidator.Validate(request);
        if (validationError != null)
            return JenisBayarSaveResult.Validation(validationError);

        if (id <= 0)
            return JenisBayarSaveResult.Validation("Id jenis bayar tidak boleh kosong.");

        var row = await _db.jenis_bayar.FirstOrDefaultAsync(j => j.id == id);
        if (row == null)
            return JenisBayarSaveResult.NotFound($"Jenis bayar dengan id '{id}' tidak ditemukan.");

        ApplyFields(row, request);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal mengubah jenis bayar {Id}", id);
            return JenisBayarSaveResult.Failed("Gagal menyimpan jenis bayar.");
        }

        _logger.LogInformation("Jenis bayar diubah: {Id}", id);
        return JenisBayarSaveResult.Ok();
    }

    public async Task<JenisBayarSaveResult> DeleteAsync(int id)
    {
        if (id <= 0)
            return JenisBayarSaveResult.Validation("Id jenis bayar tidak boleh kosong.");

        var row = await _db.jenis_bayar.FirstOrDefaultAsync(j => j.id == id);
        if (row == null)
            return JenisBayarSaveResult.NotFound($"Jenis bayar dengan id '{id}' tidak ditemukan.");

        _db.jenis_bayar.Remove(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menghapus jenis bayar {Id}", id);
            return JenisBayarSaveResult.Failed("Gagal menghapus jenis bayar.");
        }

        _logger.LogInformation("Jenis bayar dihapus: {Id}", id);
        return JenisBayarSaveResult.Ok();
    }

    private static void ApplyFields(jenis_bayar row, JenisBayarRequest request)
    {
        row.name = Clean(request.Nama);
        var photo = request.Photo?.Trim();
        row.photo = string.IsNullOrEmpty(photo) ? null : photo;
    }

    private static JenisBayarDto MapToDto(jenis_bayar row) => new()
    {
        Id = row.id,
        Nama = row.name ?? string.Empty,
        Photo = row.photo,
        CreateTime = row.create_time
    };

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;
}
