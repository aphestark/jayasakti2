using JayaSakti.Contracts;

namespace Backend.Services;

public enum KartuStokSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class KartuStokSaveResult
{
    public KartuStokSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;

    public static KartuStokSaveResult Ok() => new() { Status = KartuStokSaveStatus.Ok };
    public static KartuStokSaveResult NotFound(string error) => new() { Status = KartuStokSaveStatus.NotFound, Error = error };
    public static KartuStokSaveResult Conflict(string error) => new() { Status = KartuStokSaveStatus.Conflict, Error = error };
    public static KartuStokSaveResult Validation(string error) => new() { Status = KartuStokSaveStatus.ValidationFailed, Error = error };
    public static KartuStokSaveResult Failed(string error) => new() { Status = KartuStokSaveStatus.Failed, Error = error };
}

/// <summary>
/// CRUD kartu stok (tabel kartustok).
/// </summary>
public interface IKartuStokService
{
    Task<PagedResult<KartuStokDto>> BrowseAsync(string? search, int page, int pageSize, string? kode = null);

    Task<KartuStokDto?> GetByIdAsync(long id);

    Task<KartuStokSaveResult> CreateAsync(KartuStokRequest request);

    Task<KartuStokSaveResult> UpdateAsync(long id, KartuStokRequest request);

    Task<KartuStokSaveResult> DeleteAsync(long id);
}
