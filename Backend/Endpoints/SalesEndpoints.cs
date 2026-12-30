using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class SalesEndpoints
{
    public static void MapSalesEndpoints(this WebApplication app)
    {
        app.MapGet("/api/penjualan", async (
            int page,
            int pageSize,
            IPenjualanService penjualanService,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/penjualan -> page={Page}, pageSize={PageSize}", page, pageSize);
        
            var result = await penjualanService.BrowseAsync(page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowsePenjualan");
        
        /// <summary>
        /// Rekap omzet penjualan per jenis bayar (untuk grafik pie), filter tanggal opsional
        /// </summary>
        
        app.MapGet("/api/penjualan/omzet", async (
            DateTime? from,
            DateTime? to,
            IPenjualanService penjualanService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/penjualan/omzet -> from={From}, to={To}", from, to);
        
            var result = await penjualanService.OmzetAsync(from, to);
            return Results.Ok(result);
        })
        .WithName("BrowseOmzetPenjualan");
        
        
        /// <summary>
        /// Mendapatkan satu transaksi penjualan berdasarkan invoice (termasuk detail items)
        /// </summary>
        
        app.MapGet("/api/penjualan/{invoice}", async (
            string invoice,
            IPenjualanService penjualanService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/penjualan/{Invoice} -> invoice={Invoice}", invoice);
        
            if (string.IsNullOrWhiteSpace(invoice))
                return Results.BadRequest(new { error = "Invoice tidak boleh kosong" });
        
            var result = await penjualanService.GetByInvoiceAsync(invoice);
            if (result == null)
                return Results.NotFound(new { error = $"Transaksi dengan invoice '{invoice}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetPenjualanByInvoice");
        
        /// <summary>
        /// Membuat transaksi penjualan baru (header + detail items)
        /// </summary>
        
        app.MapPost("/api/penjualan", async (
            CreatePenjualanRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IPenjualanService penjualanService,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/penjualan -> invoice={Invoice}, items={ItemCount}",
                request.Invoice, request.Details?.Count ?? 0);
        
            var result = await penjualanService.CreateAsync(request);
            if (result.Status == PenjualanSaveStatus.Ok && result.Data != null)
            {
                logger.LogInformation("POST /api/penjualan sukses oleh {UserId} -> invoice={Invoice}",
                    operatorInfo.UserId, result.Data.Invoice);
                return Results.Created($"/api/penjualan/{Uri.EscapeDataString(result.Data.Invoice)}", result.Data);
            }
        
            logger.LogWarning("POST /api/penjualan ditolak oleh {UserId}: status={Status}, error={Error}, invoice={Invoice}, items={ItemCount}",
                operatorInfo.UserId, result.Status, result.Error, request.Invoice, request.Details?.Count ?? 0);
        
            return EndpointHelpers.MapPenjualanSaveResult(result);
        })
        .WithName("CreatePenjualan");
        
        /// <summary>
        /// Mengubah transaksi penjualan yang sudah ada (header + detail items)
        /// </summary>
        
        app.MapPut("/api/penjualan/{invoice}", async (
            string invoice,
            CreatePenjualanRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IPenjualanService penjualanService,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/penjualan/{Invoice} oleh {UserId}", invoice, operatorInfo.UserId);
        
            var result = await penjualanService.UpdateAsync(invoice, request);
            if (result.Status == PenjualanSaveStatus.Ok)
            {
                logger.LogInformation("PUT /api/penjualan sukses oleh {UserId} -> invoice={Invoice}",
                    operatorInfo.UserId, invoice);
                if (result.Data != null)
                    return Results.Ok(result.Data);
                return Results.Ok(new { message = "Tersimpan" });
            }
        
            return EndpointHelpers.MapPenjualanSaveResult(result);
        })
        .WithName("UpdatePenjualan");
        
        // â”€â”€â”€â”€ Jual Retail Endpoints â”€â”€â”€â”€
        
        /// <summary>
        /// Browse semua transaksi retail dengan paging, urut berdasarkan tgl_jual desc
        /// </summary>
    }
}
