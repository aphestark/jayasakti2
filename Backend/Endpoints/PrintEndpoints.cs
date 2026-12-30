using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class PrintEndpoints
{
    public static void MapPrintEndpoints(this WebApplication app)
    {
        app.MapPost("/api/print/nota", async (
            PrintNotaRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IReceiptPrinter printer,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            if (request == null || string.IsNullOrWhiteSpace(request.Invoice))
                return Results.BadRequest(new { error = "Data nota tidak valid." });
        
            var result = await printer.PrintNotaAsync(request);
            if (!result.Success)
            {
                logger.LogWarning("POST /api/print/nota gagal oleh {UserId} -> invoice={Invoice}: {Message}",
                    operatorInfo.UserId, request.Invoice, result.Message);
                return Results.Json(new { error = result.Message ?? "Gagal mencetak nota." },
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        
            logger.LogInformation("POST /api/print/nota sukses oleh {UserId} -> invoice={Invoice}",
                operatorInfo.UserId, request.Invoice);
            return Results.Ok(new { message = "Nota dicetak" });
        })
        .WithName("PrintNota");
        
        // ─── Master Barang Endpoints (CRUD) ───
        // CRUD master barang: rapi_brg + rapi_brg_detail (multi satuan, 1 harga)
        // + rapi_brg_harga_qty (harga sesuai qty). Mutasi wajib Bearer token sesi.
    }
}
