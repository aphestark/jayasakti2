using JayaSakti.Contracts;

namespace Backend.Services;

public enum MasterBarangSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class MasterBarangSaveResult
{
    public MasterBarangSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;

    public static MasterBarangSaveResult Ok() => new() { Status = MasterBarangSaveStatus.Ok };
    public static MasterBarangSaveResult NotFound(string error) => new() { Status = MasterBarangSaveStatus.NotFound, Error = error };
    public static MasterBarangSaveResult Conflict(string error) => new() { Status = MasterBarangSaveStatus.Conflict, Error = error };
    public static MasterBarangSaveResult Validation(string error) => new() { Status = MasterBarangSaveStatus.ValidationFailed, Error = error };
    public static MasterBarangSaveResult Failed(string error) => new() { Status = MasterBarangSaveStatus.Failed, Error = error };
}

/// <summary>
/// CRUD master barang (rapi_brg + rapi_brg_detail + rapi_brg_harga_qty)
/// dengan multi satuan, 1 harga per satuan, dan harga sesuai qty.
/// </summary>
public interface IMasterBarangService
{
    Task<PagedResult<MasterBarangDto>> BrowseAsync(string? search, int page, int pageSize);

    Task<MasterBarangDto?> GetByKodeAsync(string kode);

    /// <summary>Semua barang (tanpa foto) untuk isi sheet referensi template Excel.</summary>
    Task<List<MasterBarangDto>> GetAllAsync();

    Task<MasterBarangSaveResult> CreateAsync(MasterBarangRequest request);

    Task<MasterBarangSaveResult> UpdateAsync(string kode, MasterBarangRequest request);

    Task<MasterBarangSaveResult> DeleteAsync(string kode);

    /// <summary>
    /// Import barang dari file Excel template dengan metode upsert: kode yang
    /// sudah ada diperbarui lebih dulu, kode baru ditambah bila belum ada.
    /// Baris tidak valid dicatat di Errors dan dilewati.
    /// </summary>
    Task<MasterBarangImportResult> ImportAsync(Stream xlsxStream);

    /// <summary>Menghapus cache hasil browse/pencarian master barang.</summary>
    void InvalidateCache();
}
