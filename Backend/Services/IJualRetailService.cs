using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Service interface untuk transaksi retail (rapi_notar + rapi_notag_detail)
/// </summary>
public interface IJualRetailService
{
    /// <summary>
    /// Browse transaksi retail dengan paging, urut berdasarkan tgl_jual desc
    /// </summary>
    Task<PagedResult<JualRetailResult>> BrowseAsync(int page = 1, int pageSize = 20);

    /// <summary>
    /// Mendapatkan satu transaksi retail berdasarkan invoice, termasuk detail items
    /// </summary>
    Task<JualRetailResult?> GetByInvoiceAsync(string invoice);

    /// <summary>
    /// Membuat transaksi retail baru (header + details)
    /// </summary>
    Task<JualRetailResult> CreateAsync(CreateJualRetailRequest request);
}
