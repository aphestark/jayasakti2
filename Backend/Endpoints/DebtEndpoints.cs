using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class DebtEndpoints
{
    public static void MapDebtEndpoints(this WebApplication app)
    {
        app.MapGet("/api/kartuhutang", async (
            string? search,
            int page,
            int pageSize,
            IKartuHutangService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/kartuhutang -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseKartuHutang");
        
        app.MapGet("/api/kartuhutang/nota", async (
            string kodeSupplier,
            IKartuHutangService service,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/kartuhutang/nota -> supplier={Supplier}", kodeSupplier);
        
            var result = await service.GetNotaBelumLunasAsync(kodeSupplier);
            return Results.Ok(result);
        })
        .WithName("GetNotaBelumLunas");
        
        app.MapGet("/api/kartuhutang/{noBukti}", async (
            string noBukti,
            IKartuHutangService service) =>
        {
            var result = await service.GetByNoBuktiAsync(noBukti);
            if (result == null)
                return Results.NotFound(new { error = $"Bukti pelunasan '{noBukti}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetKartuHutangByNoBukti");
        
        app.MapPost("/api/kartuhutang", async (
            CreateKartuHutangRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IKartuHutangService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/kartuhutang -> supplier={Supplier}, nota={NotaCount}",
                request.KodeSupplier, request.Details?.Count ?? 0);
        
            var result = await service.CreateAsync(request);
            if (result.Status == KartuHutangSaveStatus.Ok && result.Data != null)
            {
                logger.LogInformation("POST /api/kartuhutang sukses oleh {UserId} -> no_bukti={NoBukti}",
                    operatorInfo.UserId, result.Data.NoBukti);
                return Results.Created($"/api/kartuhutang/{Uri.EscapeDataString(result.Data.NoBukti)}", result.Data);
            }
        
            return EndpointHelpers.MapKartuHutangSaveResult(result);
        })
        .WithName("CreateKartuHutang");
        
        // ─── Dashboard Endpoint ───
        // Ringkasan beranda: KPI hari ini, tren 7 hari, metode bayar, produk
        // terlaris, transaksi terbaru, dan peringatan stok dari data sebenarnya.
    }
}
