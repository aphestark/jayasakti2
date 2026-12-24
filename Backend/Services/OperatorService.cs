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
        var operator_ = await _db.rapi_operator
            .FirstOrDefaultAsync(o => o.userid == userId && o.sandi == hashed);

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
                AreaTran = operator_.area_tran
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

        var operator_ = await _db.rapi_operator
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.userid == normalizedUserId && o.sandi == hashed);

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
                AreaTran = operator_.area_tran
            }
        };
    }
}
