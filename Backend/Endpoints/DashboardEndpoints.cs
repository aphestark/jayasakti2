using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this WebApplication app)
    {
        app.MapGet("/api/dashboard", async (
            IDashboardService service,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/dashboard");
        
            var summary = await service.GetSummaryAsync();
            return Results.Ok(summary);
        })
        .WithName("GetDashboard");
        
        // ─── Customer Endpoints (CRUD) ───
        // CRUD master customer pada tabel customer. Mutasi wajib Bearer token sesi.
    }
}
