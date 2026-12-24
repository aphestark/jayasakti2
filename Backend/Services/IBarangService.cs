using JayaSakti.Contracts;

namespace Backend.Services;

/// <summary>
/// Service interface untuk operasi data barang
/// </summary>
public interface IBarangService
{
    /// <summary>
    /// Mencari barang berdasarkan nama (contains/search partial)
    /// </summary>
    /// <param name="keyword">Kata kunci pencarian nama barang</param>
    /// <param name="maxResults">Maksimal hasil yang dikembalikan (default 50)</param>
    Task<List<BarangSearchResult>> SearchByNameAsync(string keyword, int maxResults = 50);

    /// <summary>
    /// Browse semua barang dengan paging, diurutkan berdasarkan nama
    /// </summary>
    /// <param name="page">Nomor halaman (1-based)</param>
    /// <param name="pageSize">Jumlah item per halaman</param>
    Task<PagedResult<BarangSearchResult>> BrowseAsync(int page = 1, int pageSize = 20);

    /// <summary>
    /// Mengambil daftar kategori (kelompok) unik dari tabel barang, diurutkan A-Z
    /// </summary>
    Task<List<CategoryResult>> GetCategoriesAsync();

    /// <summary>
    /// Menghapus semua cache barang (daftar kategori & hasil browse) agar
    /// request berikutnya mengambil data segar dari database.
    /// </summary>
    void InvalidateCache();
}
