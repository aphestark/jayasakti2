using JayaSakti.Contracts;

namespace Backend.Services;

public enum CustomerSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class CustomerSaveResult
{
    public CustomerSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;
    /// <summary>Kode customer yang dibuat (create). Terisi bila Status = Ok.</summary>
    public string? CreatedId { get; init; }

    public static CustomerSaveResult Ok(string? createdId = null) =>
        new() { Status = CustomerSaveStatus.Ok, CreatedId = createdId };
    public static CustomerSaveResult NotFound(string error) => new() { Status = CustomerSaveStatus.NotFound, Error = error };
    public static CustomerSaveResult Conflict(string error) => new() { Status = CustomerSaveStatus.Conflict, Error = error };
    public static CustomerSaveResult Validation(string error) => new() { Status = CustomerSaveStatus.ValidationFailed, Error = error };
    public static CustomerSaveResult Failed(string error) => new() { Status = CustomerSaveStatus.Failed, Error = error };
}

/// <summary>
/// CRUD master customer (tabel customer).
/// </summary>
public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> BrowseAsync(string? search, int page, int pageSize);

    Task<CustomerDto?> GetByIdAsync(string idCustomer);

    Task<CustomerSaveResult> CreateAsync(CustomerRequest request);

    Task<CustomerSaveResult> UpdateAsync(string idCustomer, CustomerRequest request);

    Task<CustomerSaveResult> DeleteAsync(string idCustomer);
}
