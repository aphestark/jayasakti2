using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/settings/store", async (
            IAppSettingService settings,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("GET /api/settings/store");
        
            var info = await settings.GetStoreAsync();
            return Results.Ok(info);
        })
        .WithName("GetStoreSetting");
        
        /// <summary>
        /// Menyimpan identitas toko. Wajib login (Bearer token dari /auth/login).
        /// </summary>
        
        app.MapPut("/api/settings/store", async (
            UpdateStoreRequest request,
            HttpRequest httpRequest,
            IAppSettingService settings,
            IAuthSessionStore sessions,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            if (string.IsNullOrWhiteSpace(request.StoreName))
                return Results.BadRequest(new { error = "Nama toko tidak boleh kosong" });
        
            var saved = await settings.UpdateStoreAsync(request.StoreName, request.Tagline);
            if (!saved)
                return Results.BadRequest(new { error = "Nama toko tidak boleh kosong" });
        
            logger.LogInformation("Identitas toko diubah oleh operator {UserId}", operatorInfo.UserId);
        
            var info = await settings.GetStoreAsync();
            return Results.Ok(info);
        })
        .WithName("UpdateStoreSetting");
        
        // ─── Print Nota Endpoint ───
        // Cetak langsung ke printer default mesin Backend tanpa dialog browser.
        // Wajib login (cookie/Bearer sesi) dan tetap dilindungi X-App-Key.
    }
}
