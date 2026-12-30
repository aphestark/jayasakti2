using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class BarangEndpoints
{
    public static void MapBarangEndpoints(this WebApplication app)
    {
        app.MapGet("/api/barang/search", async (
            string keyword,
            int maxResults,
            IBarangService barangService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/barang/search -> keyword={Keyword}, maxResults={MaxResults}", keyword, maxResults);
        
            if (maxResults <= 0) maxResults = 50;
            if (maxResults > 200) maxResults = 200;
        
            if (string.IsNullOrWhiteSpace(keyword))
            {
                logger.LogWarning("Search keyword is empty or whitespace");
                return Results.BadRequest(new { error = "Keyword pencarian tidak boleh kosong" });
            }
        
            var results = await barangService.SearchByNameAsync(keyword, maxResults);
            logger.LogDebug("Search returned {Count} results", results.Count);
            return Results.Ok(results);
        })
        .WithName("SearchBarang");
        
        /// <summary>
        /// Browse semua barang dengan paging, urut berdasarkan nama
        /// </summary>
        
        app.MapGet("/api/barang", async (
            int page,
            int pageSize,
            IBarangService barangService,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/barang -> page={Page}, pageSize={PageSize}", page, pageSize);
        
            var result = await barangService.BrowseAsync(page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseBarang");
        
        /// <summary>
        /// Mengambil daftar kategori (kelompok) unik dari tabel barang
        /// </summary>
        
        app.MapGet("/api/barang/kategori", async (
            IBarangService barangService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/barang/kategori");
        
            var categories = await barangService.GetCategoriesAsync();
            return Results.Ok(categories);
        })
        .WithName("GetBarangCategories");
        
        /// <summary>
        /// Menghapus cache barang (kategori & hasil browse) agar request berikutnya
        /// mengambil data segar dari database. Dapat dipanggil dari luar (mis. setelah
        /// data barang diubah langsung di DB) untuk memastikan data tetap fresh.
        /// </summary>
        
        app.MapPost("/api/barang/cache/invalidate", (
            IBarangService barangService,
            ILogger<Program> logger) =>
        {
            logger.LogInformation("POST /api/barang/cache/invalidate");
        
            barangService.InvalidateCache();
            return Results.Ok(new { message = "Cache barang berhasil di-invalidate" });
        })
        .WithName("InvalidateBarangCache");
        
        // â”€â”€â”€â”€ Penjualan Endpoints â”€â”€â”€â”€
        
        /// <summary>
        /// Browse semua transaksi penjualan dengan paging, urut berdasarkan tgl_jual desc
        /// </summary>
    }
}
