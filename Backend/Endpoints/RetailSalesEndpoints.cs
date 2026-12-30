using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class RetailSalesEndpoints
{
    public static void MapRetailSalesEndpoints(this WebApplication app)
    {
        app.MapGet("/api/jualretail", async (
            int page,
            int pageSize,
            IJualRetailService jualRetailService,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/jualretail -> page={Page}, pageSize={PageSize}", page, pageSize);
        
            var result = await jualRetailService.BrowseAsync(page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseJualRetail");
        
        /// <summary>
        /// Mendapatkan satu transaksi retail berdasarkan invoice (termasuk detail items)
        /// </summary>
        
        app.MapGet("/api/jualretail/{invoice}", async (
            string invoice,
            IJualRetailService jualRetailService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/jualretail/{Invoice} -> invoice={Invoice}", invoice);
        
            if (string.IsNullOrWhiteSpace(invoice))
                return Results.BadRequest(new { error = "Invoice tidak boleh kosong" });
        
            var result = await jualRetailService.GetByInvoiceAsync(invoice);
            if (result == null)
                return Results.NotFound(new { error = $"Transaksi retail dengan invoice '{invoice}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetJualRetailByInvoice");
        
        /// <summary>
        /// Membuat transaksi retail baru (header + detail items)
        /// </summary>
        
        app.MapPost("/api/jualretail", async (
            CreateJualRetailRequest request,
            IJualRetailService jualRetailService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("POST /api/jualretail -> items={ItemCount}",
                request.Details?.Count ?? 0);
        
            // Nomor invoice di-generate server-side (format yyyyMMdd00001 dst.),
            // sehingga nilai Invoice dari client tidak dipakai.
        
            if (request.Details == null || request.Details.Count == 0)
                return Results.BadRequest(new { error = "Minimal harus ada 1 detail item" });
        
            try
            {
                var result = await jualRetailService.CreateAsync(request);
                logger.LogInformation("POST /api/jualretail sukses -> invoice={Invoice}, items={ItemCount}",
                    result.Invoice, result.Details?.Count ?? 0);
                return Results.Created($"/api/jualretail/{result.Invoice}", result);
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "Gagal menyimpan transaksi retail -> invoice={Invoice}, items={ItemCount}",
                    request.Invoice, request.Details?.Count ?? 0);
                return Results.Json(
                    new { error = "Gagal menyimpan transaksi. Coba lagi." },
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("CreateJualRetail");
        
        // â”€â”€â”€â”€ Operator / Login Endpoints â”€â”€â”€â”€
        
        /// <summary>
        /// Login operator menggunakan userid dan password (di-hash MD5)
        /// </summary>
    }
}
