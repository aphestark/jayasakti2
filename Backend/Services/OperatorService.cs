using JayaSakti.Contracts;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace Backend.Services;

/// <summary>
/// Implementasi service autentikasi operator dengan Entity Framework
/// </summary>
public class OperatorService : IOperatorService
{
    private readonly rapi_dbContext _db;
    private readonly ILogger<OperatorService> _logger;

    public OperatorService(rapi_dbContext db, ILogger<OperatorService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<LoginResult> LoginAsync(string userId, string password)
    {
        _logger.LogInformation("Login attempt for user: {UserId}", userId);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
        {
            return new LoginResult { Success = false, Message = "User id dan password tidak boleh kosong" };
        }

        var hashed = ComputeMd5(password);

        // 1) Login sales: cocokkan id_sales (kode sales) + password dari tabel rapi_sales.
        //    Password bisa tersimpan plaintext maupun MD5, keduanya dicoba agar kompatibel.
        var sales = await _db.rapi_sales
            .FirstOrDefaultAsync(s => s.id_sales == userId
                                      && (s.password == password || s.password == hashed));

        if (sales != null)
        {
            _logger.LogInformation("Login sales berhasil untuk kode: {UserId}", userId);
            return new LoginResult
            {
                Success = true,
                Message = "Login berhasil",
                Data = new OperatorInfo
                {
                    UserId = sales.id_sales,
                    Nama = sales.customer,
                    Hak = 1,
                    AreaTran = 2
                }
            };
        }

        // 2) Fallback: login operator (userid + sandi MD5) agar tetap kompatibel.
        //    Proyeksi hanya kolom yang ada di tabel (area_tran tidak selalu ada).
        var operator_ = await _db.rapi_operator
            .AsNoTracking()
            .Where(o => o.userid == userId && o.sandi == hashed)
            .Select(o => new { o.userid, o.hak })
            .FirstOrDefaultAsync();

        if (operator_ == null)
        {
            _logger.LogWarning("Login gagal untuk user: {UserId}", userId);
            return new LoginResult { Success = false, Message = "User id atau password salah" };
        }

        _logger.LogInformation("Login berhasil untuk user: {UserId}", userId);

        return new LoginResult
        {
            Success = true,
            Message = "Login berhasil",
            Data = new OperatorInfo
            {
                UserId = operator_.userid,
                Nama = operator_.userid,
                Hak = operator_.hak,
                AreaTran = null
            }
        };
    }

    /// <summary>
    /// Menghitung hash MD5 (lowercase hex) dari sebuah string
    /// </summary>
    private static string ComputeMd5(string input)
    {
        using var md5 = MD5.Create();
        var bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
        var sb = new StringBuilder();
        foreach (var b in bytes)
            sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    /// <summary>
    /// Login khusus operator: mencocokkan kolom userid dan sandi (MD5) pada
    /// tabel rapi_operator saja, tanpa fallback ke tabel rapi_sales.
    /// </summary>
    public async Task<LoginResult> LoginOperatorAsync(string userId, string password)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
        {
            return new LoginResult { Success = false, Message = "User id dan sandi tidak boleh kosong" };
        }

        // Trim agar spasi tak sengaja dari input form tidak menggagalkan login.
        var normalizedUserId = userId.Trim();
        var hashed = ComputeMd5(password);

        _logger.LogInformation("Login operator attempt for user: {UserId}", normalizedUserId);

        // Proyeksi hanya kolom yang dipakai login. Tabel rapi_operator di
        // database hanya punya userid, hak, dan sandi (tanpa area_tran).
        var operator_ = await _db.rapi_operator
            .AsNoTracking()
            .Where(o => o.userid == normalizedUserId && o.sandi == hashed)
            .Select(o => new { o.userid, o.hak })
            .FirstOrDefaultAsync();

        if (operator_ == null)
        {
            // Jangan bedakan pesan "user tidak ada" dan "sandi salah".
            _logger.LogWarning("Login operator gagal untuk user: {UserId}", normalizedUserId);
            return new LoginResult { Success = false, Message = "User id atau sandi salah" };
        }

        _logger.LogInformation("Login operator berhasil untuk user: {UserId}", normalizedUserId);

        return new LoginResult
        {
            Success = true,
            Message = "Login berhasil",
            Data = new OperatorInfo
            {
                UserId = operator_.userid,
                Nama = operator_.userid,
                Hak = operator_.hak,
                AreaTran = null
            }
        };
    }

    public async Task<PagedResult<OperatorDto>> BrowseAsync(string? search, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var keyword = search?.Trim() ?? string.Empty;
        var query = _db.rapi_operator.AsNoTracking();

        if (keyword.Length > 0)
            query = query.Where(o => o.userid.Contains(keyword));

        var totalCount = await query.CountAsync();

        var rows = await query
            .OrderBy(o => o.userid)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<OperatorDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = rows.Select(MapToDto).ToList()
        };
    }

    public async Task<OperatorDto?> GetByIdAsync(string userId)
    {
        var key = userId?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return null;

        var row = await _db.rapi_operator
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.userid == key);

        return row == null ? null : MapToDto(row);
    }

    public async Task<OperatorSaveResult> CreateAsync(OperatorRequest request)
    {
        var validationError = OperatorValidator.Validate(request, isUpdate: false);
        if (validationError != null)
            return OperatorSaveResult.Validation(validationError);

        var id = request.UserId.Trim();
        var exists = await _db.rapi_operator.AnyAsync(o => o.userid == id);
        if (exists)
            return OperatorSaveResult.Conflict($"User id '{id}' sudah dipakai operator lain.");

        var row = new rapi_operator
        {
            userid = id,
            sandi = ComputeMd5(request.Sandi.Trim())
        };
        ApplyFields(row, request);
        _db.rapi_operator.Add(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menambah operator {UserId}", id);
            return OperatorSaveResult.Failed("Gagal menyimpan operator.");
        }

        _logger.LogInformation("Operator dibuat: {UserId}", id);
        return OperatorSaveResult.Ok();
    }

    public async Task<OperatorSaveResult> UpdateAsync(string userId, OperatorRequest request)
    {
        var validationError = OperatorValidator.Validate(request, isUpdate: true);
        if (validationError != null)
            return OperatorSaveResult.Validation(validationError);

        var key = userId?.Trim() ?? string.Empty;
        var bodyId = request.UserId.Trim();

        if (!string.Equals(key, bodyId, StringComparison.OrdinalIgnoreCase))
            return OperatorSaveResult.Validation("User id pada URL dan body tidak sama.");

        var row = await _db.rapi_operator.FirstOrDefaultAsync(o => o.userid == key);
        if (row == null)
            return OperatorSaveResult.NotFound($"Operator '{key}' tidak ditemukan.");

        ApplyFields(row, request);

        // Sandi kosong pada edit = tetap pakai sandi lama.
        var sandi = request.Sandi?.Trim() ?? string.Empty;
        if (sandi.Length > 0)
            row.sandi = ComputeMd5(sandi);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal mengubah operator {UserId}", key);
            return OperatorSaveResult.Failed("Gagal menyimpan operator.");
        }

        _logger.LogInformation("Operator diubah: {UserId}", key);
        return OperatorSaveResult.Ok();
    }

    public async Task<OperatorSaveResult> DeleteAsync(string userId)
    {
        var key = userId?.Trim() ?? string.Empty;
        if (key.Length == 0)
            return OperatorSaveResult.Validation("User id tidak boleh kosong.");

        var row = await _db.rapi_operator.FirstOrDefaultAsync(o => o.userid == key);
        if (row == null)
            return OperatorSaveResult.NotFound($"Operator '{key}' tidak ditemukan.");

        _db.rapi_operator.Remove(row);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Gagal menghapus operator {UserId}", key);
            return OperatorSaveResult.Failed("Gagal menghapus operator.");
        }

        _logger.LogInformation("Operator dihapus: {UserId}", key);
        return OperatorSaveResult.Ok();
    }

    private static void ApplyFields(rapi_operator row, OperatorRequest request)
    {
        row.hak = request.Hak;
    }

    private static OperatorDto MapToDto(rapi_operator row) => new()
    {
        UserId = row.userid,
        Hak = row.hak
    };
}
