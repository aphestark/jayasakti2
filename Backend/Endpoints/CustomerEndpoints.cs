using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class CustomerEndpoints
{
    public static void MapCustomerEndpoints(this WebApplication app)
    {
        app.MapGet("/api/customer", async (
            string? search,
            int page,
            int pageSize,
            ICustomerService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/customer -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseCustomer");
        
        app.MapGet("/api/customer/{id}", async (
            string id,
            ICustomerService service) =>
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return Results.NotFound(new { error = $"Customer '{id}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetCustomerById");
        
        app.MapPost("/api/customer", async (
            CustomerRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            ICustomerService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/customer -> id={IdCustomer}", request.IdCustomer);
        
            var result = await service.CreateAsync(request);
            // Kode bisa otomatis dibuat server; pakai kode hasil (bukan dari body)
            // untuk header Location.
            return EndpointHelpers.MapCustomerSaveResult(result,
                createdId: result.CreatedId ?? request.IdCustomer?.Trim() ?? string.Empty);
        })
        .WithName("CreateCustomer");
        
        app.MapPut("/api/customer/{id}", async (
            string id,
            CustomerRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            ICustomerService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/customer/{IdCustomer}", id);
        
            var result = await service.UpdateAsync(id, request);
            return EndpointHelpers.MapCustomerSaveResult(result);
        })
        .WithName("UpdateCustomer");
        
        app.MapDelete("/api/customer/{id}", async (
            string id,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            ICustomerService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/customer/{IdCustomer}", id);
        
            var result = await service.DeleteAsync(id);
            return EndpointHelpers.MapCustomerSaveResult(result);
        })
        .WithName("DeleteCustomer");
    }
}
