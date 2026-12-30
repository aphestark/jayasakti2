using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class JenisBayarEndpoints
{
    public static void MapJenisBayarEndpoints(this WebApplication app)
    {
        app.MapGet("/api/jenis-bayar", async (
            string? search,
            int page,
            int pageSize,
            IJenisBayarService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/jenis-bayar -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseJenisBayar");
        
        app.MapGet("/api/jenis-bayar/{id}", async (
            int id,
            IJenisBayarService service) =>
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return Results.NotFound(new { error = $"Jenis bayar dengan id '{id}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetJenisBayarById");
        
        app.MapPost("/api/jenis-bayar", async (
            JenisBayarRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IJenisBayarService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/jenis-bayar -> nama={Nama}", request.Nama);
        
            var result = await service.CreateAsync(request);
            return EndpointHelpers.MapJenisBayarSaveResult(result);
        })
        .WithName("CreateJenisBayar");
        
        app.MapPut("/api/jenis-bayar/{id}", async (
            int id,
            JenisBayarRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IJenisBayarService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/jenis-bayar/{Id}", id);
        
            var result = await service.UpdateAsync(id, request);
            return EndpointHelpers.MapJenisBayarSaveResult(result);
        })
        .WithName("UpdateJenisBayar");
        
        app.MapDelete("/api/jenis-bayar/{id}", async (
            int id,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IJenisBayarService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/jenis-bayar/{Id}", id);
        
            var result = await service.DeleteAsync(id);
            return EndpointHelpers.MapJenisBayarSaveResult(result);
        })
        .WithName("DeleteJenisBayar");
        
        // ─── Kartu Stok Endpoints (CRUD) ───
        // CRUD kartu stok pada tabel kartustok. Mutasi wajib Bearer token sesi.
    }
}
