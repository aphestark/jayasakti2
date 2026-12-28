using JayaSakti.Contracts;

namespace Backend.Services;

public enum PembelianSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class PembelianSaveResult
{
    public PembelianSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;
    public PembelianDto? Data { get; init; }

    public static PembelianSaveResult Ok(PembelianDto? data = null) =>
        new() { Status = PembelianSaveStatus.Ok, Data = data };
    public static PembelianSaveResult NotFound(string error) =>
        new() { Status = PembelianSaveStatus.NotFound, Error = error };
    public static PembelianSaveResult Conflict(string error) =>
        new() { Status = PembelianSaveStatus.Conflict, Error = error };
    public static PembelianSaveResult Validation(string error) =>
        new() { Status = PembelianSaveStatus.ValidationFailed, Error = error };
    public static PembelianSaveResult Failed(string error) =>
        new() { Status = PembelianSaveStatus.Failed, Error = error };
}

/// <summary>
/// Transaksi pembelian (tabel tb_beli + tb_detail_beli). Simpan pembelian
/// menambah stok barang di rapi_brg dan mencatat mutasi masuk di kartustok.
/// </summary>
public interface IPembelianService
{
    Task<PagedResult<PembelianDto>> BrowseAsync(string? search, int page, int pageSize);

    Task<PembelianDto?> GetByNoTranAsync(string noTran);

    Task<PembelianSaveResult> CreateAsync(CreatePembelianRequest request);

    /// <summary>
    /// Ubah header + detail pembelian. Stok rapi_brg dan kartustok disesuaikan
    /// sebesar selisih qty masuk (barang lama vs baru).
    /// </summary>
    Task<PembelianSaveResult> UpdateAsync(string noTran, CreatePembelianRequest request);

    /// <summary>
    /// Hapus header + detail pembelian. Stok rapi_brg dikurangi kembali dan
    /// mutasi keluar dicatat di kartustok. Gagal bila stok tidak cukup.
    /// </summary>
    Task<PembelianSaveResult> DeleteAsync(string noTran);
}
