using JayaSakti.Contracts;

namespace Backend.Services;

public enum PenjualanSaveStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationFailed,
    Failed
}

public class PenjualanSaveResult
{
    public PenjualanSaveStatus Status { get; init; }
    public string Error { get; init; } = string.Empty;
    public PenjualanResult? Data { get; init; }

    public static PenjualanSaveResult Ok(PenjualanResult? data = null) =>
        new() { Status = PenjualanSaveStatus.Ok, Data = data };
    public static PenjualanSaveResult NotFound(string error) =>
        new() { Status = PenjualanSaveStatus.NotFound, Error = error };
    public static PenjualanSaveResult Conflict(string error) =>
        new() { Status = PenjualanSaveStatus.Conflict, Error = error };
    public static PenjualanSaveResult Validation(string error) =>
        new() { Status = PenjualanSaveStatus.ValidationFailed, Error = error };
    public static PenjualanSaveResult Failed(string error) =>
        new() { Status = PenjualanSaveStatus.Failed, Error = error };
}

/// <summary>
/// Service interface untuk transaksi penjualan (tabel nota_retail + nota_detail).
/// Simpan penjualan mengurangi stok barang di rapi_brg dan mencatat mutasi
/// keluar di kartustok sebesar qty dalam satuan terkecil (qty x isi_satuan).
/// </summary>
public interface IPenjualanService
{
    /// <summary>
    /// Browse transaksi penjualan dengan paging, urut berdasarkan tgl_jual desc
    /// </summary>
    Task<PagedResult<PenjualanResult>> BrowseAsync(int page = 1, int pageSize = 20);

    /// <summary>
    /// Mendapatkan satu transaksi penjualan berdasarkan invoice, termasuk detail items
    /// </summary>
    Task<PenjualanResult?> GetByInvoiceAsync(string invoice);

    /// <summary>
    /// Membuat transaksi penjualan baru (header + details)
    /// </summary>
    Task<PenjualanSaveResult> CreateAsync(CreatePenjualanRequest request);

    /// <summary>
    /// Ubah header + detail penjualan. Stok rapi_brg dan kartustok disesuaikan
    /// sebesar selisih qty keluar dalam satuan terkecil (data lama vs baru).
    /// </summary>
    Task<PenjualanSaveResult> UpdateAsync(string invoice, CreatePenjualanRequest request);

    /// <summary>
    /// Rekap omzet penjualan (total grand + jumlah nota) per jenis bayar,
    /// hanya nota aktif (status_data = 1), dengan filter tanggal opsional.
    /// </summary>
    Task<List<OmzetPenjualanItem>> OmzetAsync(DateTime? from, DateTime? to);
}
