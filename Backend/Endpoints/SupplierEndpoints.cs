using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class SupplierEndpoints
{
    public static void MapSupplierEndpoints(this WebApplication app)
    {
        app.MapGet("/api/supplier", async (
            string? search,
            int page,
            int pageSize,
            ISupplierService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/supplier -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseSupplier");
        
        app.MapGet("/api/supplier/{id}", async (
            string id,
            ISupplierService service) =>
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return Results.NotFound(new { error = $"Supplier '{id}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetSupplierById");
        
        app.MapPost("/api/supplier", async (
            SupplierRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            ISupplierService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/supplier -> id={IdSupplier}", request.IdSupplier);
        
            var result = await service.CreateAsync(request);
            // Kode bisa otomatis dibuat server; pakai kode hasil (bukan dari body)
            // untuk header Location.
            return EndpointHelpers.MapSupplierSaveResult(result,
                createdId: result.CreatedId ?? request.IdSupplier?.Trim() ?? string.Empty);
        })
        .WithName("CreateSupplier");
        
        app.MapPut("/api/supplier/{id}", async (
            string id,
            SupplierRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            ISupplierService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/supplier/{IdSupplier}", id);
        
            var result = await service.UpdateAsync(id, request);
            return EndpointHelpers.MapSupplierSaveResult(result);
        })
        .WithName("UpdateSupplier");
        
        app.MapDelete("/api/supplier/{id}", async (
            string id,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            ISupplierService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/supplier/{IdSupplier}", id);
        
            var result = await service.DeleteAsync(id);
            return EndpointHelpers.MapSupplierSaveResult(result);
        })
        .WithName("DeleteSupplier");
        
        // ─── Operator CRUD Endpoints ───
        // CRUD operator pada tabel rapi_operator. Mutasi wajib Bearer token sesi.
        // Hak: 100 = Admin, 50 = Kasir.
    }
}
