using JayaSakti.Contracts;

namespace Backend.Services;

public enum SupplierSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class SupplierSaveResult
{
    public SupplierSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;
    /// <summary>Kode supplier yang dibuat (create). Terisi bila Status = Ok.</summary>
    public string? CreatedId { get; init; }

    public static SupplierSaveResult Ok(string? createdId = null) =>
        new() { Status = SupplierSaveStatus.Ok, CreatedId = createdId };
    public static SupplierSaveResult NotFound(string error) => new() { Status = SupplierSaveStatus.NotFound, Error = error };
    public static SupplierSaveResult Conflict(string error) => new() { Status = SupplierSaveStatus.Conflict, Error = error };
    public static SupplierSaveResult Validation(string error) => new() { Status = SupplierSaveStatus.ValidationFailed, Error = error };
    public static SupplierSaveResult Failed(string error) => new() { Status = SupplierSaveStatus.Failed, Error = error };
}

/// <summary>
/// CRUD master supplier (tabel rapi_supplier).
/// </summary>
public interface ISupplierService
{
    Task<PagedResult<SupplierDto>> BrowseAsync(string? search, int page, int pageSize);

    Task<SupplierDto?> GetByIdAsync(string idSupplier);

    Task<SupplierSaveResult> CreateAsync(SupplierRequest request);

    Task<SupplierSaveResult> UpdateAsync(string idSupplier, SupplierRequest request);

    Task<SupplierSaveResult> DeleteAsync(string idSupplier);
}
