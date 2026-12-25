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

    Task<PagedResult<OperatorDto>> BrowseAsync(string? search, int page, int pageSize);

    Task<OperatorDto?> GetByIdAsync(string userId);

    Task<OperatorSaveResult> CreateAsync(OperatorRequest request);

    Task<OperatorSaveResult> UpdateAsync(string userId, OperatorRequest request);

    Task<OperatorSaveResult> DeleteAsync(string userId);
}

public enum OperatorSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class OperatorSaveResult
{
    public OperatorSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;

    public static OperatorSaveResult Ok() => new() { Status = OperatorSaveStatus.Ok };
    public static OperatorSaveResult NotFound(string error) => new() { Status = OperatorSaveStatus.NotFound, Error = error };
    public static OperatorSaveResult Conflict(string error) => new() { Status = OperatorSaveStatus.Conflict, Error = error };
    public static OperatorSaveResult Validation(string error) => new() { Status = OperatorSaveStatus.ValidationFailed, Error = error };
    public static OperatorSaveResult Failed(string error) => new() { Status = OperatorSaveStatus.Failed, Error = error };
}
