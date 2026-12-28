using JayaSakti.Contracts;

namespace Backend.Services;

public enum JenisBayarSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class JenisBayarSaveResult
{
    public JenisBayarSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;

    public static JenisBayarSaveResult Ok() => new() { Status = JenisBayarSaveStatus.Ok };
    public static JenisBayarSaveResult NotFound(string error) => new() { Status = JenisBayarSaveStatus.NotFound, Error = error };
    public static JenisBayarSaveResult Conflict(string error) => new() { Status = JenisBayarSaveStatus.Conflict, Error = error };
    public static JenisBayarSaveResult Validation(string error) => new() { Status = JenisBayarSaveStatus.ValidationFailed, Error = error };
    public static JenisBayarSaveResult Failed(string error) => new() { Status = JenisBayarSaveStatus.Failed, Error = error };
}

/// <summary>
/// CRUD master jenis bayar (tabel rapi_jenisbayar).
/// </summary>
public interface IJenisBayarService
{
    Task<PagedResult<JenisBayarDto>> BrowseAsync(string? search, int page, int pageSize);

    Task<JenisBayarDto?> GetByIdAsync(int id);

    Task<JenisBayarSaveResult> CreateAsync(JenisBayarRequest request);

    Task<JenisBayarSaveResult> UpdateAsync(int id, JenisBayarRequest request);

    Task<JenisBayarSaveResult> DeleteAsync(int id);
}
