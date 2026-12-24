using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Service interface untuk transaksi penjualan (rapi_notag + rapi_notag_detail)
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
    Task<PenjualanResult> CreateAsync(CreatePenjualanRequest request);
}
