using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Service untuk autentikasi operator
/// </summary>
public interface IOperatorService
{
    /// <summary>
    /// Memvalidasi kredensial operator (userid + password MD5)
    /// </summary>
    /// <param name="userId">User id operator</param>
    /// <param name="password">Password plaintext (akan di-hash MD5)</param>
    Task<LoginResult> LoginAsync(string userId, string password);

    /// <summary>
    /// Memvalidasi kredensial operator HANYA dari tabel rapi_operator
    /// (kolom userid dan sandi yang tersimpan sebagai MD5).
    /// Dipakai oleh halaman login WebApp.
    /// </summary>
    /// <param name="userId">User id operator (kolom userid)</param>
    /// <param name="password">Sandi plaintext (akan di-hash MD5)</param>
    Task<LoginResult> LoginOperatorAsync(string userId, string password);
}
