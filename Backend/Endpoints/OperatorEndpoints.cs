using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class OperatorEndpoints
{
    public static void MapOperatorEndpoints(this WebApplication app)
    {
        app.MapPost("/api/operator/login", async (
            LoginRequest request,
            IOperatorService operatorService,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("POST /api/operator/login -> userId={UserId}", request.UserId);
        
            if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Password))
                return Results.BadRequest(new { error = "User id dan password tidak boleh kosong" });
        
            var result = await operatorService.LoginAsync(request.UserId, request.Password);
        
            if (!result.Success)
                return Results.Json(new { error = result.Message }, statusCode: StatusCodes.Status401Unauthorized);
        
            return Results.Ok(result);
        })
        .WithName("LoginOperator");
        
        // â”€â”€â”€â”€ Operator Auth Endpoints (khusus WebApp) â”€â”€â”€â”€
        // Alur: POST /api/operator/auth/login -> dapat token.
        //       GET  /api/operator/auth/me     -> validasi token, dipakai saat load halaman.
        //       POST /api/operator/auth/logout -> hapus sesi.
        
        /// <summary>
        /// Login operator memakai tabel rapi_operator (userid + sandi MD5) dan
        /// menerbitkan token sesi baru.
        /// </summary>
        
        app.MapPost("/api/operator/auth/login", async (
            LoginRequest request,
            IOperatorService operatorService,
            IAuthSessionStore sessions,
            ILoginGuardService loginGuard,
            HttpContext httpContext,
            ILogger<Program> logger) =>
        {
            logger.LogDebug("POST /api/operator/auth/login -> userId={UserId}", request.UserId);
        
            if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Password))
                return Results.BadRequest(new { error = "User id dan sandi tidak boleh kosong" });
        
            var guard = loginGuard.CheckAttempt(request.UserId, request.CaptchaId, request.CaptchaAnswer);
        
            if (guard.Status == LoginGuardCheckStatus.Locked)
            {
                httpContext.Response.Headers.RetryAfter = guard.Protection.RetryAfterSeconds.ToString();
                return Results.Json(EndpointHelpers.BuildLoginError(
                    $"Terlalu banyak percobaan login gagal. Coba lagi dalam {EndpointHelpers.FormatPenaltyDuration(guard.Protection.RetryAfterSeconds)}.",
                    guard.Protection), statusCode: StatusCodes.Status429TooManyRequests);
            }
        
            if (guard.Status is LoginGuardCheckStatus.CaptchaRequired or LoginGuardCheckStatus.CaptchaInvalid)
            {
                var message = guard.Status == LoginGuardCheckStatus.CaptchaRequired
                    ? "Jawab captcha terlebih dahulu."
                    : "Jawaban captcha salah. Coba lagi.";
                return Results.Json(EndpointHelpers.BuildLoginError(message, guard.Protection),
                    statusCode: StatusCodes.Status400BadRequest);
            }
        
            var result = await operatorService.LoginOperatorAsync(request.UserId, request.Password);
        
            if (!result.Success || result.Data == null)
            {
                var protection = loginGuard.RecordFailure(request.UserId);
                logger.LogWarning(
                    "Login operator gagal untuk user: {UserId} (percobaan ke-{Attempts}, pinalti {PenaltySeconds} detik)",
                    request.UserId, protection.FailedAttempts, protection.RetryAfterSeconds);
        
                if (protection.RetryAfterSeconds > 0)
                    httpContext.Response.Headers.RetryAfter = protection.RetryAfterSeconds.ToString();
        
                var message = protection.RetryAfterSeconds > 0
                    ? $"Login gagal. Terlalu banyak percobaan, coba lagi dalam {EndpointHelpers.FormatPenaltyDuration(protection.RetryAfterSeconds)}."
                    : result.Message;
        
                return Results.Json(EndpointHelpers.BuildLoginError(message, protection),
                    statusCode: protection.RetryAfterSeconds > 0
                        ? StatusCodes.Status429TooManyRequests
                        : StatusCodes.Status401Unauthorized);
            }
        
            loginGuard.RecordSuccess(request.UserId);
        
            var (token, expiresAt) = sessions.CreateSession(result.Data);
            httpContext.Response.Cookies.Append(EndpointHelpers.AuthCookieName, token, EndpointHelpers.CreateAuthCookieOptions(expiresAt));
        
            return Results.Ok(new OperatorLoginResponse
            {
                Success = true,
                Message = result.Message,
                Token = string.Empty,
                ExpiresAt = expiresAt,
                Data = result.Data
            });
        })
        .WithName("AuthLoginOperator");
        
        /// <summary>
        /// Status perlindungan login (wajib captcha / sisa pinalti) untuk satu user id.
        /// Dipakai halaman login untuk menampilkan captcha dan hitung mundur pinalti.
        /// </summary>
        
        app.MapGet("/api/operator/auth/login-status", (string? userId, ILoginGuardService loginGuard) =>
        {
            return Results.Ok(loginGuard.GetStatus(userId));
        })
        .WithName("AuthLoginStatus");
        
        /// <summary>
        /// Mengembalikan data operator pemilik token. Dipakai WebApp untuk memastikan
        /// sesi di localStorage masih valid sebelum menampilkan halaman terproteksi.
        /// </summary>
        
        app.MapGet("/api/operator/auth/me", (HttpRequest request, IAuthSessionStore sessions) =>
        {
            var token = EndpointHelpers.ReadSessionToken(request);
            var info = sessions.GetSession(token);
        
            if (info == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            return Results.Ok(info);
        })
        .WithName("AuthMeOperator");
        
        /// <summary>
        /// Mengakhiri sesi operator (logout).
        /// </summary>
        
        app.MapPost("/api/operator/auth/logout", (HttpRequest request, IAuthSessionStore sessions) =>
        {
            sessions.RemoveSession(EndpointHelpers.ReadSessionToken(request));
            request.HttpContext.Response.Cookies.Delete(EndpointHelpers.AuthCookieName, EndpointHelpers.CreateAuthCookieOptions(DateTimeOffset.UtcNow));
            return Results.Ok(new { message = "Logout berhasil" });
        })
        .WithName("AuthLogoutOperator");
        
        // â”€â”€â”€â”€ App Settings Endpoints â”€â”€â”€â”€
        // Identitas toko disimpan di tabel app_setting sehingga bisa diubah tanpa deploy.
        
        /// <summary>
        /// Mengambil identitas toko (nama + tagline). Publik karena dipakai halaman
        /// login sebelum user terautentikasi.
        /// </summary>
        
        app.MapGet("/api/operator", async (
            string? search,
            int page,
            int pageSize,
            IOperatorService service,
            ILogger<Program> logger) =>
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
        
            logger.LogDebug("GET /api/operator -> search={Search}, page={Page}, pageSize={PageSize}",
                search, page, pageSize);
        
            var result = await service.BrowseAsync(search, page, pageSize);
            return Results.Ok(result);
        })
        .WithName("BrowseOperator");
        
        app.MapGet("/api/operator/{id}", async (
            string id,
            IOperatorService service) =>
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return Results.NotFound(new { error = $"Operator '{id}' tidak ditemukan" });
        
            return Results.Ok(result);
        })
        .WithName("GetOperatorById");
        
        app.MapPost("/api/operator", async (
            OperatorRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IOperatorService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("POST /api/operator -> userId={UserId}", request.UserId);
        
            var result = await service.CreateAsync(request);
            return EndpointHelpers.MapOperatorSaveResult(result, request.UserId);
        })
        .WithName("CreateOperator");
        
        app.MapPut("/api/operator/{id}", async (
            string id,
            OperatorRequest request,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IOperatorService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("PUT /api/operator/{UserId}", id);
        
            var result = await service.UpdateAsync(id, request);
            return EndpointHelpers.MapOperatorSaveResult(result);
        })
        .WithName("UpdateOperator");
        
        app.MapDelete("/api/operator/{id}", async (
            string id,
            HttpRequest httpRequest,
            IAuthSessionStore sessions,
            IOperatorService service,
            ILogger<Program> logger) =>
        {
            var operatorInfo = sessions.GetSession(EndpointHelpers.ReadSessionToken(httpRequest));
            if (operatorInfo == null)
                return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
                    statusCode: StatusCodes.Status401Unauthorized);
        
            logger.LogDebug("DELETE /api/operator/{UserId}", id);
        
            var result = await service.DeleteAsync(id);
            return EndpointHelpers.MapOperatorSaveResult(result);
        })
        .WithName("DeleteOperator");
        
        // ─── Jenis Bayar Endpoints (CRUD) ───
        // CRUD master jenis bayar pada tabel jenis_bayar. Mutasi wajib Bearer token sesi.
    }
}
