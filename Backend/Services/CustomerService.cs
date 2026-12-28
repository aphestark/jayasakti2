using Backend.Models;
using JayaSakti.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Implementasi EF Core CRUD master customer pada tabel customer
/// (kolom: idcustomer, nama, alamat, telp).
/// </summary>
public class CustomerService : ICustomerService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(rapi_dbContext db, ILogger<CustomerService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<CustomerDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.customer.AsNoTracking();

        if (keyword.Length > 0)
        {
            query = query.Where(c =>
                (c.nama != null && c.nama.Contains(keyword)) ||
                c.idcustomer.Contains(keyword) ||
                (c.alamat != null && c.alamat.Contains(keyword)) ||
                (c.telp != null && c.telp.Contains(keyword)));
        }

        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderBy(c => c.nama).ThenBy(c => c.idcustomer)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<CustomerDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = rows.Select(MapToDto).ToList()
        };
    }

    public async Task<CustomerDto?> GetByIdAsync(string idCustomer)
    {
        var key = idCustomer?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return null;

        var row = await _db.customer
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.idcustomer == key);

        return row == null ? null : MapToDto(row);
    }

    public async Task<CustomerSaveResult> CreateAsync(CustomerRequest request)
    {
        var validationError = CustomerValidator.Validate(request, isUpdate: false);
        if (validationError != null)
            return CustomerSaveResult.Validation(validationError);

        var suppliedId = request.IdCustomer?.Trim() ?? string.Empty;
        var autoGenerate = suppliedId.Length == 0;

        // Kode otomatis: CS + tahun + nomor urut 4 digit (mis. CS20260002).
        // Diulang maks. 3x bila kode bentrok karena dua tambah bersamaan.
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var id = autoGenerate ? await GenerateNextIdAsync() : suppliedId;

            if (!autoGenerate)
            {
                var exists = await _db.customer.AnyAsync(c => c.idcustomer == id);
                if (exists)
                    return CustomerSaveResult.Conflict($"Kode customer '{id}' sudah dipakai customer lain.");
            }

            var row = new customer { idcustomer = id };
            ApplyFields(row, request);
            _db.customer.Add(row);

            try
            {
                await _db.SaveChangesAsync();
                _logger.LogInformation("Customer dibuat: {IdCustomer}", id);
                return CustomerSaveResult.Ok(id);
            }
            catch (DbUpdateException ex)
            {
                _db.Entry(row).State = EntityState.Detached;
                if (autoGenerate && attempt < 3)
                {
                    _logger.LogWarning(ex, "Kode otomatis {IdCustomer} bentrok, coba nomor berikutnya", id);
                    continue;
                }
                _logger.LogError(ex, "Gagal menambah customer {IdCustomer}", id);
                return CustomerSaveResult.Failed("Gagal menyimpan customer.");
            }
        }

        return CustomerSaveResult.Failed("Gagal membuat kode customer otomatis.");
    }

    /// <summary>
    /// Membuat kode customer berikutnya: "CS" + tahun berjalan + nomor urut
    /// 4 digit, satu lebih besar dari nomor terbesar tahun ini
    /// (mis. CS20260001 -> CS20260002).
    /// </summary>
    private async Task<string> GenerateNextIdAsync()
    {
        var prefix = $"CS{DateTime.Now.Year}";
        var ids = await _db.customer.AsNoTracking().Select(c => c.idcustomer).ToListAsync();
        var max = 0;
        foreach (var id in ids)
        {
            if (id == null || id.Length <= prefix.Length ||
                !id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            if (int.TryParse(id.Substring(prefix.Length), out var number) && number > max)
                max = number;
        }
        return $"{prefix}{max + 1:D4}";
    }

    public async Task<CustomerSaveResult> UpdateAsync(string idCustomer, CustomerRequest request)
    {
        var validationError = CustomerValidator.Validate(request, isUpdate: true);
        if (validationError != null)
            return CustomerSaveResult.Validation(validationError);

        var key = idCustomer?.Trim() ?? string.Empty;
        var bodyId = request.IdCustomer.Trim();

        if (!string.Equals(key, bodyId, StringComparison.OrdinalIgnoreCase))
            return CustomerSaveResult.Validation("Kode customer pada URL dan body tidak sama.");

        var row = await _db.customer.FirstOrDefaultAsync(c => c.idcustomer == key);
        if (row == null)
            return CustomerSaveResult.NotFound($"Customer '{key}' tidak ditemukan.");

        ApplyFields(row, request);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal mengubah customer {IdCustomer}", key);
            return CustomerSaveResult.Failed("Gagal menyimpan customer.");
        }

        _logger.LogInformation("Customer diubah: {IdCustomer}", key);
        return CustomerSaveResult.Ok();
    }

    public async Task<CustomerSaveResult> DeleteAsync(string idCustomer)
    {
        var key = idCustomer?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return CustomerSaveResult.Validation("Kode customer tidak boleh kosong.");

        var row = await _db.customer.FirstOrDefaultAsync(c => c.idcustomer == key);
        if (row == null)
            return CustomerSaveResult.NotFound($"Customer '{key}' tidak ditemukan.");

        _db.customer.Remove(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menghapus customer {IdCustomer}", key);
            return CustomerSaveResult.Failed("Gagal menghapus customer.");
        }

        _logger.LogInformation("Customer dihapus: {IdCustomer}", key);
        return CustomerSaveResult.Ok();
    }

    private static void ApplyFields(customer row, CustomerRequest request)
    {
        row.nama = Clean(request.Nama);
        row.alamat = Clean(request.Alamat);
        row.telp = Clean(request.Telp);
    }

    private static CustomerDto MapToDto(customer row) => new()
    {
        IdCustomer = row.idcustomer ?? string.Empty,
        Nama = row.nama ?? string.Empty,
        Alamat = row.alamat ?? string.Empty,
        Telp = row.telp ?? string.Empty
    };

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;
}
