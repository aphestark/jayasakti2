using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class MasterBarangEndpoints
{
    public static void MapMasterBarangEndpoints(this WebApplication app)
    {
        app.MapGet("/api/master-barang", async (
            string? search,
            int page,
            int pageSize,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/master-barang -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseMasterBarang");
        
        /// <summary>
        /// Download template Excel untuk import master barang.
        /// Layout mendukung multi satuan dan harga menurut qty, plus sheet referensi
        /// berisi barang yang sudah ada di database.
        /// </summary>
        
        app.MapGet("/api/master-barang/template", async (
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            var existing = await service.GetAllAsync();
            var bytes = MasterBarangExcel.BuildTemplate(existing);
            logger.LogInformation(
                "Template Excel master barang diunduh oleh operator {UserId} ({Count} barang referensi)",
                operatorInfo.UserId, existing.Count);
        
            return Results.File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                MasterBarangExcel.TemplateFileName);
        })
        .WithName("DownloadMasterBarangTemplate");
        
        /// <summary>
        /// Menghapus cache browse/pencarian master barang agar pengambilan berikutnya
        /// membaca data segar dari database. Dipanggil tombol Reset di WebApp.
        /// </summary>
        
        app.MapPost("/api/master-barang/cache/invalidate", (
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            service.InvalidateCache();
            logger.LogInformation("Cache master barang di-invalidate oleh operator {UserId}", operatorInfo.UserId);
        
            return Results.Ok(new { message = "Cache master barang berhasil di-invalidate" });
        })
        .WithName("InvalidateMasterBarangCache");
        
        /// <summary>
        /// Import master barang dari file Excel template (.xlsx, maks 5 MB).
        /// Upsert: kode yang sudah ada diperbarui lebih dulu, kode baru ditambah.
        /// </summary>
        
        app.MapPost("/api/master-barang/import", async (
            IFormFile file,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { error = "File Excel kosong." });
        
            if (file.Length > 5 * 1024 * 1024)
                return Results.BadRequest(new { error = "Ukuran file maksimal 5 MB." });
        
            if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { error = "Format file harus .xlsx." });
        
            logger.LogInformation("POST /api/master-barang/import -> file={File}, size={Size}",
                file.FileName, file.Length);
        
            await using var stream = file.OpenReadStream();
            var result = await service.ImportAsync(stream);
        
            logger.LogInformation(
                "Import master barang oleh operator {UserId} -> total={Total}, dibuat={Created}, diubah={Updated}, gagal={Failed}",
                operatorInfo.UserId, result.TotalBarang, result.Created, result.Updated, result.Errors.Count);
        
            return Results.Ok(result);
        })
        .DisableAntiforgery()
        .WithName("ImportMasterBarang");
        
        app.MapGet("/api/master-barang/{kode}", async (
            string kode,
            IMasterBarangService service) =>
        {
            var result = await service.GetByKodeAsync(kode);
            if (result == null)
                return Results.NotFound(new { error = $"Barang '{kode}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetMasterBarangByKode");
        
        app.MapPost("/api/master-barang", async (
            MasterBarangRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/master-barang -> kode={Kode}, satuan={SatuanCount}",
                request.KodeBrg, request.Details?.Count ?? 0);
        
            var result = await service.CreateAsync(request);
            return EndpointHelpers.MapSaveResult(result, createdKode: request.KodeBrg?.Trim() ?? string.Empty);
        })
        .WithName("CreateMasterBarang");
        
        app.MapPut("/api/master-barang/{kode}", async (
            string kode,
            MasterBarangRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/master-barang/{Kode}", kode);
        
            var result = await service.UpdateAsync(kode, request);
            return EndpointHelpers.MapSaveResult(result);
        })
        .WithName("UpdateMasterBarang");
        
        app.MapDelete("/api/master-barang/{kode}", async (
            string kode,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IMasterBarangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/master-barang/{Kode}", kode);
        
            var result = await service.DeleteAsync(kode);
            return EndpointHelpers.MapSaveResult(result);
        })
        .WithName("DeleteMasterBarang");
        
        // ─── Supplier Endpoints (CRUD) ───
        // CRUD master supplier pada tabel rapi_supplier. Mutasi wajib Bearer token sesi.
    }
}
