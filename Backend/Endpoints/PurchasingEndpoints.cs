using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class PurchasingEndpoints
{
    public static void MapPurchasingEndpoints(this WebApplication app)
    {
        app.MapGet("/api/pembelian", async (
            string? search,
            int page,
            int pageSize,
            IPembelianService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/pembelian -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowsePembelian");
        
        app.MapGet("/api/pembelian/{noTran}", async (
            string noTran,
            IPembelianService service) =>
        {
            var result = await service.GetByNoTranAsync(noTran);
            if (result == null)
                return Results.NotFound(new { error = $"Pembelian '{noTran}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetPembelianByNoTran");
        
        app.MapPost("/api/pembelian", async (
            CreatePembelianRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IPembelianService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/pembelian -> items={ItemCount}", request.Details?.Count ?? 0);
        
            var result = await service.CreateAsync(request);
            if (result.Status == PembelianSaveStatus.Ok && result.Data != null)
            {
                logger.LogInformation("POST /api/pembelian sukses oleh {UserId} -> no_tran={NoTran}",
                    operatorInfo.UserId, result.Data.NoTran);
                return Results.Created($"/api/pembelian/{Uri.EscapeDataString(result.Data.NoTran)}", result.Data);
            }
        
            return EndpointHelpers.MapPembelianSaveResult(result);
        })
        .WithName("CreatePembelian");
        
        app.MapPut("/api/pembelian/{noTran}", async (
            string noTran,
            CreatePembelianRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IPembelianService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/pembelian/{NoTran} oleh {UserId}", noTran, operatorInfo.UserId);
        
            var result = await service.UpdateAsync(noTran, request);
            if (result.Status == PembelianSaveStatus.Ok)
            {
                logger.LogInformation("PUT /api/pembelian sukses oleh {UserId} -> no_tran={NoTran}",
                    operatorInfo.UserId, noTran);
                if (result.Data != null)
                    return Results.Ok(result.Data);
                return Results.Ok(new { message = "Tersimpan" });
            }
        
            return EndpointHelpers.MapPembelianSaveResult(result);
        })
        .WithName("UpdatePembelian");
        
        app.MapDelete("/api/pembelian/{noTran}", async (
            string noTran,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IPembelianService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/pembelian/{NoTran} oleh {UserId}", noTran, operatorInfo.UserId);
        
            var result = await service.DeleteAsync(noTran);
            if (result.Status == PembelianSaveStatus.Ok)
            {
                logger.LogInformation("DELETE /api/pembelian sukses oleh {UserId} -> no_tran={NoTran}",
                    operatorInfo.UserId, noTran);
                return Results.Ok(new { message = "Terhapus" });
            }
        
            return EndpointHelpers.MapPembelianSaveResult(result);
        })
        .WithName("DeletePembelian");
        
        // ─── Kartu Hutang Endpoints ───
        // Pembayaran tagihan pembelian pada tabel tb_kartuhutang + tb_kartuhutang_detail.
        // Simpan pembayaran mengurangi sisa_hutang dan menambah sudah_bayar di tb_beli.
        // Mutasi (POST) wajib sesi login.
    }
}
