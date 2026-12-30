using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class StockEndpoints
{
    public static void MapStockEndpoints(this WebApplication app)
    {
        app.MapGet("/api/kartustok", async (
            string? search,
            string? kode,
            int page,
            int pageSize,
            IKartuStokService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/kartustok -> search={Search}, kode={Kode}, page={Page}, pageSize={PageSize}",
                search, kode, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize, kode);
            return Results.Ok(result);
        })
        .WithName("BrowseKartuStok");
        
        app.MapGet("/api/kartustok/{id:long}", async (
            long id,
            IKartuStokService service) =>
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return Results.NotFound(new { error = $"Kartu stok dengan id '{id}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetKartuStokById");
        
        app.MapPost("/api/kartustok", async (
            KartuStokRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IKartuStokService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/kartustok -> referensi={Referensi}, kode={Kode}",
                request.NoReferensi, request.KodeBrg);
        
            var result = await service.CreateAsync(request);
            return EndpointHelpers.MapKartuStokSaveResult(result);
        })
        .WithName("CreateKartuStok");
        
        app.MapPut("/api/kartustok/{id:long}", async (
            long id,
            KartuStokRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IKartuStokService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/kartustok/{Id}", id);
        
            var result = await service.UpdateAsync(id, request);
            return EndpointHelpers.MapKartuStokSaveResult(result);
        })
        .WithName("UpdateKartuStok");
        
        app.MapDelete("/api/kartustok/{id:long}", async (
            long id,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IKartuStokService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/kartustok/{Id}", id);
        
            var result = await service.DeleteAsync(id);
            return EndpointHelpers.MapKartuStokSaveResult(result);
        })
        .WithName("DeleteKartuStok");
        
        // ─── Pembelian Endpoints ───
        // Transaksi pembelian pada tabel tb_beli + tb_detail_beli. Simpan pembelian
        // menambah stok di rapi_brg dan mencatat mutasi masuk di kartustok.
        // Mutasi (POST) wajib sesi login.
    }
}
