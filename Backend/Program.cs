using JayaSakti.Contracts;
using Backend.Models;
using Backend.Services;
using Backend.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using OpenTelemetry.Logs;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
const string AuthCookieName = "jayasakti.session";

// Nonaktifkan HTTPS redirection di development (Aspire + certificate issues)
if (builder.Environment.IsDevelopment())
{
    builder.Services.Configure<Microsoft.AspNetCore.HttpsPolicy.HttpsRedirectionOptions>(
        options => options.HttpsPort = null);
}

// Tulis log ke console dan file harian; simpan maksimal 30 file.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File(
        path: Path.Combine(builder.Environment.ContentRootPath, "logs", "retail-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();

// OpenTelemetry: kirim traces, metrics, dan logs ke Aspire dashboard via OTLP.
// Aktif hanya jika OTEL_EXPORTER_OTLP_ENDPOINT diset (lokal via AppHost, produksi via env container).
var otelEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
if (!string.IsNullOrEmpty(otelEndpoint))
{
    var otelBuilder = builder.Services.AddOpenTelemetry()
        .ConfigureResource(r => r.AddService(
            serviceName: builder.Configuration["OTEL_SERVICE_NAME"] ?? "jayasakti-api",
            serviceVersion: typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0"))
        .WithTracing(t => t
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddOtlpExporter())
        .WithMetrics(m => m
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddRuntimeInstrumentation()
            .AddOtlpExporter());

    otelBuilder.WithLogging(l => l.AddOtlpExporter());
}

builder.Services.AddDbContext<rapi_dbContext>(
    options => options.UseMySql(builder.Configuration.GetConnectionString("DefaultConnection"), 
    new MariaDbServerVersion(new Version(10, 11, 0))));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Terlalu banyak permintaan. Coba lagi beberapa saat." },
            cancellationToken);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetClientPartitionKey(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Register application services
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IBarangService, BarangService>();
builder.Services.AddScoped<IMasterBarangService, MasterBarangService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IPenjualanService, PenjualanService>();
builder.Services.AddScoped<IJualRetailService, JualRetailService>();
builder.Services.AddScoped<IOperatorService, OperatorService>();
builder.Services.AddScoped<IJenisBayarService, JenisBayarService>();
builder.Services.AddScoped<IKartuStokService, KartuStokService>();
builder.Services.AddScoped<IPembelianService, PembelianService>();
builder.Services.AddScoped<IKartuHutangService, KartuHutangService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
// Cetak nota langsung ke printer default mesin Backend (Windows raw printing).
builder.Services.AddSingleton<IReceiptPrinter, WindowsRawReceiptPrinter>();
// Sesi login operator untuk WebApp (token opaque di IMemoryCache).
builder.Services.AddSingleton<IAuthSessionStore, AuthSessionStore>();
// Perlindungan login WebApp: captcha penjumlahan + pinalti bertingkat.
builder.Services.AddSingleton<ILoginGuardService, LoginGuardService>();
// Identitas toko (tabel app_setting).
builder.Services.AddScoped<IAppSettingService, AppSettingService>();

// CORS: WebApp (Blazor WebAssembly) berjalan di origin berbeda dari Backend,
// sehingga browser akan memblokir request lintas origin tanpa kebijakan ini.
// Origins dapat ditambah lewat konfigurasi "Cors:AllowedOrigins".
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

const string WebAppCorsPolicy = "WebAppPolicy";

builder.Services.AddCors(options =>
{
    options.AddPolicy(WebAppCorsPolicy, policy =>
    {
        policy
            .WithOrigins(allowedOrigins.Length > 0
                ? allowedOrigins
                : new[]
                {
                    "http://localhost:5219",
                    "https://localhost:7113"
                })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseSwagger();
app.UseSwaggerUI();

// Harus dipanggil sebelum endpoint agar preflight OPTIONS ikut tertangani.
app.UseCors(WebAppCorsPolicy);
app.UseRateLimiter();
app.UseMiddleware<AppKeyMiddleware>();

// Log API outcomes, including failed CRUD requests, without recording request bodies.
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    options.GetLevel = (httpContext, _, exception) =>
        exception != null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError
            ? Serilog.Events.LogEventLevel.Error
            : httpContext.Response.StatusCode >= StatusCodes.Status400BadRequest
                ? Serilog.Events.LogEventLevel.Warning
                : Serilog.Events.LogEventLevel.Information;
});

// â”€â”€â”€â”€ API Endpoints â”€â”€â”€â”€

/// <summary>
/// Mencari barang berdasarkan nama (partial match / contains)
/// </summary>
app.MapGet("/api/barang/search", async (
    string keyword,
    int maxResults,
    IBarangService barangService,
    ILogger<Program> logger) =>
{
    logger.LogDebug("GET /api/barang/search -> keyword={Keyword}, maxResults={MaxResults}", keyword, maxResults);

    if (maxResults <= 0) maxResults = 50;
    if (maxResults > 200) maxResults = 200;

    if (string.IsNullOrWhiteSpace(keyword))
    {
        logger.LogWarning("Search keyword is empty or whitespace");
        return Results.BadRequest(new { error = "Keyword pencarian tidak boleh kosong" });
    }

    var results = await barangService.SearchByNameAsync(keyword, maxResults);
    logger.LogDebug("Search returned {Count} results", results.Count);
    return Results.Ok(results);
})
.WithName("SearchBarang");

/// <summary>
/// Browse semua barang dengan paging, urut berdasarkan nama
/// </summary>
app.MapGet("/api/barang", async (
    int page,
    int pageSize,
    IBarangService barangService,
    ILogger<Program> logger) =>
{
    if (page <= 0) page = 1;
    if (pageSize <= 0) pageSize = 20;

    logger.LogDebug("GET /api/barang -> page={Page}, pageSize={PageSize}", page, pageSize);

    var result = await barangService.BrowseAsync(page, pageSize);
    return Results.Ok(result);
})
.WithName("BrowseBarang");

/// <summary>
/// Mengambil daftar kategori (kelompok) unik dari tabel barang
/// </summary>
app.MapGet("/api/barang/kategori", async (
    IBarangService barangService,
    ILogger<Program> logger) =>
{
    logger.LogDebug("GET /api/barang/kategori");

    var categories = await barangService.GetCategoriesAsync();
    return Results.Ok(categories);
})
.WithName("GetBarangCategories");

/// <summary>
/// Menghapus cache barang (kategori & hasil browse) agar request berikutnya
/// mengambil data segar dari database. Dapat dipanggil dari luar (mis. setelah
/// data barang diubah langsung di DB) untuk memastikan data tetap fresh.
/// </summary>
app.MapPost("/api/barang/cache/invalidate", (
    IBarangService barangService,
    ILogger<Program> logger) =>
{
    logger.LogInformation("POST /api/barang/cache/invalidate");

    barangService.InvalidateCache();
    return Results.Ok(new { message = "Cache barang berhasil di-invalidate" });
})
.WithName("InvalidateBarangCache");

// â”€â”€â”€â”€ Penjualan Endpoints â”€â”€â”€â”€

/// <summary>
/// Browse semua transaksi penjualan dengan paging, urut berdasarkan tgl_jual desc
/// </summary>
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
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

    return MapPenjualanSaveResult(result);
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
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

    return MapPenjualanSaveResult(result);
})
.WithName("UpdatePenjualan");

// â”€â”€â”€â”€ Jual Retail Endpoints â”€â”€â”€â”€

/// <summary>
/// Browse semua transaksi retail dengan paging, urut berdasarkan tgl_jual desc
/// </summary>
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
        return Results.Json(BuildLoginError(
            $"Terlalu banyak percobaan login gagal. Coba lagi dalam {FormatPenaltyDuration(guard.Protection.RetryAfterSeconds)}.",
            guard.Protection), statusCode: StatusCodes.Status429TooManyRequests);
    }

    if (guard.Status is LoginGuardCheckStatus.CaptchaRequired or LoginGuardCheckStatus.CaptchaInvalid)
    {
        var message = guard.Status == LoginGuardCheckStatus.CaptchaRequired
            ? "Jawab captcha terlebih dahulu."
            : "Jawaban captcha salah. Coba lagi.";
        return Results.Json(BuildLoginError(message, guard.Protection),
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
            ? $"Login gagal. Terlalu banyak percobaan, coba lagi dalam {FormatPenaltyDuration(protection.RetryAfterSeconds)}."
            : result.Message;

        return Results.Json(BuildLoginError(message, protection),
            statusCode: protection.RetryAfterSeconds > 0
                ? StatusCodes.Status429TooManyRequests
                : StatusCodes.Status401Unauthorized);
    }

    loginGuard.RecordSuccess(request.UserId);

    var (token, expiresAt) = sessions.CreateSession(result.Data);
    httpContext.Response.Cookies.Append(AuthCookieName, token, CreateAuthCookieOptions(expiresAt));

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
    var token = ReadSessionToken(request);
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
    sessions.RemoveSession(ReadSessionToken(request));
    request.HttpContext.Response.Cookies.Delete(AuthCookieName, CreateAuthCookieOptions(DateTimeOffset.UtcNow));
    return Results.Ok(new { message = "Logout berhasil" });
})
.WithName("AuthLogoutOperator");

// â”€â”€â”€â”€ App Settings Endpoints â”€â”€â”€â”€
// Identitas toko disimpan di tabel app_setting sehingga bisa diubah tanpa deploy.

/// <summary>
/// Mengambil identitas toko (nama + tagline). Publik karena dipakai halaman
/// login sebelum user terautentikasi.
/// </summary>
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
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

app.MapPost("/api/print/nota", async (
    PrintNotaRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IReceiptPrinter printer,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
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

app.MapGet("/api/master-barang", async (
    string? search,
    int page,
    int pageSize,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    if (page <= 0) page = 1;
    if (pageSize <= 0) pageSize = 20;

    logger.LogDebug("GET /api/master-barang -> search={Search}, page={Page}, pageSize={PageSize}",
        search, page, pageSize);

    var result = await service.BrowseAsync(search, page, pageSize);
    return Results.Ok(result);
})
.WithName("BrowseMasterBarang");

/// <summary>
/// Download template Excel untuk import master barang.
/// Layout mendukung multi satuan dan harga menurut qty, plus sheet referensi
/// berisi barang yang sudah ada di database.
/// </summary>
app.MapGet("/api/master-barang/template", async (
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    var existing = await service.GetAllAsync();
    var bytes = MasterBarangExcel.BuildTemplate(existing);
    logger.LogInformation(
        "Template Excel master barang diunduh oleh operator {UserId} ({Count} barang referensi)",
        operatorInfo.UserId, existing.Count);

    return Results.File(
        bytes,
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        MasterBarangExcel.TemplateFileName);
})
.WithName("DownloadMasterBarangTemplate");

/// <summary>
/// Menghapus cache browse/pencarian master barang agar pengambilan berikutnya
/// membaca data segar dari database. Dipanggil tombol Reset di WebApp.
/// </summary>
app.MapPost("/api/master-barang/cache/invalidate", (
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    service.InvalidateCache();
    logger.LogInformation("Cache master barang di-invalidate oleh operator {UserId}", operatorInfo.UserId);

    return Results.Ok(new { message = "Cache master barang berhasil di-invalidate" });
})
.WithName("InvalidateMasterBarangCache");

/// <summary>
/// Import master barang dari file Excel template (.xlsx, maks 5 MB).
/// Upsert: kode yang sudah ada diperbarui lebih dulu, kode baru ditambah.
/// </summary>
app.MapPost("/api/master-barang/import", async (
    IFormFile file,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    if (file == null || file.Length == 0)
        return Results.BadRequest(new { error = "File Excel kosong." });

    if (file.Length > 5 * 1024 * 1024)
        return Results.BadRequest(new { error = "Ukuran file maksimal 5 MB." });

    if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new { error = "Format file harus .xlsx." });

    logger.LogInformation("POST /api/master-barang/import -> file={File}, size={Size}",
        file.FileName, file.Length);

    await using var stream = file.OpenReadStream();
    var result = await service.ImportAsync(stream);

    logger.LogInformation(
        "Import master barang oleh operator {UserId} -> total={Total}, dibuat={Created}, diubah={Updated}, gagal={Failed}",
        operatorInfo.UserId, result.TotalBarang, result.Created, result.Updated, result.Errors.Count);

    return Results.Ok(result);
})
.DisableAntiforgery()
.WithName("ImportMasterBarang");

app.MapGet("/api/master-barang/{kode}", async (
    string kode,
    IMasterBarangService service) =>
{
    var result = await service.GetByKodeAsync(kode);
    if (result == null)
        return Results.NotFound(new { error = $"Barang '{kode}' tidak ditemukan" });

    return Results.Ok(result);
})
.WithName("GetMasterBarangByKode");

app.MapPost("/api/master-barang", async (
    MasterBarangRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/master-barang -> kode={Kode}, satuan={SatuanCount}",
        request.KodeBrg, request.Details?.Count ?? 0);

    var result = await service.CreateAsync(request);
    return MapSaveResult(result, createdKode: request.KodeBrg?.Trim() ?? string.Empty);
})
.WithName("CreateMasterBarang");

app.MapPut("/api/master-barang/{kode}", async (
    string kode,
    MasterBarangRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/master-barang/{Kode}", kode);

    var result = await service.UpdateAsync(kode, request);
    return MapSaveResult(result);
})
.WithName("UpdateMasterBarang");

app.MapDelete("/api/master-barang/{kode}", async (
    string kode,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/master-barang/{Kode}", kode);

    var result = await service.DeleteAsync(kode);
    return MapSaveResult(result);
})
.WithName("DeleteMasterBarang");

// ─── Supplier Endpoints (CRUD) ───
// CRUD master supplier pada tabel rapi_supplier. Mutasi wajib Bearer token sesi.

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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/supplier -> id={IdSupplier}", request.IdSupplier);

    var result = await service.CreateAsync(request);
    // Kode bisa otomatis dibuat server; pakai kode hasil (bukan dari body)
    // untuk header Location.
    return MapSupplierSaveResult(result,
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/supplier/{IdSupplier}", id);

    var result = await service.UpdateAsync(id, request);
    return MapSupplierSaveResult(result);
})
.WithName("UpdateSupplier");

app.MapDelete("/api/supplier/{id}", async (
    string id,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    ISupplierService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/supplier/{IdSupplier}", id);

    var result = await service.DeleteAsync(id);
    return MapSupplierSaveResult(result);
})
.WithName("DeleteSupplier");

// ─── Operator CRUD Endpoints ───
// CRUD operator pada tabel rapi_operator. Mutasi wajib Bearer token sesi.
// Hak: 100 = Admin, 50 = Kasir.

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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/operator -> userId={UserId}", request.UserId);

    var result = await service.CreateAsync(request);
    return MapOperatorSaveResult(result, request.UserId);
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/operator/{UserId}", id);

    var result = await service.UpdateAsync(id, request);
    return MapOperatorSaveResult(result);
})
.WithName("UpdateOperator");

app.MapDelete("/api/operator/{id}", async (
    string id,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IOperatorService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/operator/{UserId}", id);

    var result = await service.DeleteAsync(id);
    return MapOperatorSaveResult(result);
})
.WithName("DeleteOperator");

// ─── Jenis Bayar Endpoints (CRUD) ───
// CRUD master jenis bayar pada tabel jenis_bayar. Mutasi wajib Bearer token sesi.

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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/jenis-bayar -> nama={Nama}", request.Nama);

    var result = await service.CreateAsync(request);
    return MapJenisBayarSaveResult(result);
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/jenis-bayar/{Id}", id);

    var result = await service.UpdateAsync(id, request);
    return MapJenisBayarSaveResult(result);
})
.WithName("UpdateJenisBayar");

app.MapDelete("/api/jenis-bayar/{id}", async (
    int id,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IJenisBayarService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/jenis-bayar/{Id}", id);

    var result = await service.DeleteAsync(id);
    return MapJenisBayarSaveResult(result);
})
.WithName("DeleteJenisBayar");

// ─── Kartu Stok Endpoints (CRUD) ───
// CRUD kartu stok pada tabel kartustok. Mutasi wajib Bearer token sesi.

app.MapGet("/api/kartustok", async (
    string? search,
    string? kode,
    int page,
    int pageSize,
    IKartuStokService service,
    ILogger<Program> logger) =>
{
    if (page <= 0) page = 1;
    if (pageSize <= 0) pageSize = 20;

    logger.LogDebug("GET /api/kartustok -> search={Search}, kode={Kode}, page={Page}, pageSize={PageSize}",
        search, kode, page, pageSize);

    var result = await service.BrowseAsync(search, page, pageSize, kode);
    return Results.Ok(result);
})
.WithName("BrowseKartuStok");

app.MapGet("/api/kartustok/{id:long}", async (
    long id,
    IKartuStokService service) =>
{
    var result = await service.GetByIdAsync(id);
    if (result == null)
        return Results.NotFound(new { error = $"Kartu stok dengan id '{id}' tidak ditemukan" });

    return Results.Ok(result);
})
.WithName("GetKartuStokById");

app.MapPost("/api/kartustok", async (
    KartuStokRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IKartuStokService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/kartustok -> referensi={Referensi}, kode={Kode}",
        request.NoReferensi, request.KodeBrg);

    var result = await service.CreateAsync(request);
    return MapKartuStokSaveResult(result);
})
.WithName("CreateKartuStok");

app.MapPut("/api/kartustok/{id:long}", async (
    long id,
    KartuStokRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IKartuStokService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/kartustok/{Id}", id);

    var result = await service.UpdateAsync(id, request);
    return MapKartuStokSaveResult(result);
})
.WithName("UpdateKartuStok");

app.MapDelete("/api/kartustok/{id:long}", async (
    long id,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IKartuStokService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/kartustok/{Id}", id);

    var result = await service.DeleteAsync(id);
    return MapKartuStokSaveResult(result);
})
.WithName("DeleteKartuStok");

// ─── Pembelian Endpoints ───
// Transaksi pembelian pada tabel tb_beli + tb_detail_beli. Simpan pembelian
// menambah stok di rapi_brg dan mencatat mutasi masuk di kartustok.
// Mutasi (POST) wajib sesi login.

app.MapGet("/api/pembelian", async (
    string? search,
    int page,
    int pageSize,
    IPembelianService service,
    ILogger<Program> logger) =>
{
    if (page <= 0) page = 1;
    if (pageSize <= 0) pageSize = 20;

    logger.LogDebug("GET /api/pembelian -> search={Search}, page={Page}, pageSize={PageSize}",
        search, page, pageSize);

    var result = await service.BrowseAsync(search, page, pageSize);
    return Results.Ok(result);
})
.WithName("BrowsePembelian");

app.MapGet("/api/pembelian/{noTran}", async (
    string noTran,
    IPembelianService service) =>
{
    var result = await service.GetByNoTranAsync(noTran);
    if (result == null)
        return Results.NotFound(new { error = $"Pembelian '{noTran}' tidak ditemukan" });

    return Results.Ok(result);
})
.WithName("GetPembelianByNoTran");

app.MapPost("/api/pembelian", async (
    CreatePembelianRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IPembelianService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/pembelian -> items={ItemCount}", request.Details?.Count ?? 0);

    var result = await service.CreateAsync(request);
    if (result.Status == PembelianSaveStatus.Ok && result.Data != null)
    {
        logger.LogInformation("POST /api/pembelian sukses oleh {UserId} -> no_tran={NoTran}",
            operatorInfo.UserId, result.Data.NoTran);
        return Results.Created($"/api/pembelian/{Uri.EscapeDataString(result.Data.NoTran)}", result.Data);
    }

    return MapPembelianSaveResult(result);
})
.WithName("CreatePembelian");

app.MapPut("/api/pembelian/{noTran}", async (
    string noTran,
    CreatePembelianRequest request,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IPembelianService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/pembelian/{NoTran} oleh {UserId}", noTran, operatorInfo.UserId);

    var result = await service.UpdateAsync(noTran, request);
    if (result.Status == PembelianSaveStatus.Ok)
    {
        logger.LogInformation("PUT /api/pembelian sukses oleh {UserId} -> no_tran={NoTran}",
            operatorInfo.UserId, noTran);
        if (result.Data != null)
            return Results.Ok(result.Data);
        return Results.Ok(new { message = "Tersimpan" });
    }

    return MapPembelianSaveResult(result);
})
.WithName("UpdatePembelian");

app.MapDelete("/api/pembelian/{noTran}", async (
    string noTran,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IPembelianService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/pembelian/{NoTran} oleh {UserId}", noTran, operatorInfo.UserId);

    var result = await service.DeleteAsync(noTran);
    if (result.Status == PembelianSaveStatus.Ok)
    {
        logger.LogInformation("DELETE /api/pembelian sukses oleh {UserId} -> no_tran={NoTran}",
            operatorInfo.UserId, noTran);
        return Results.Ok(new { message = "Terhapus" });
    }

    return MapPembelianSaveResult(result);
})
.WithName("DeletePembelian");

// ─── Kartu Hutang Endpoints ───
// Pembayaran tagihan pembelian pada tabel tb_kartuhutang + tb_kartuhutang_detail.
// Simpan pembayaran mengurangi sisa_hutang dan menambah sudah_bayar di tb_beli.
// Mutasi (POST) wajib sesi login.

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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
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

    return MapKartuHutangSaveResult(result);
})
.WithName("CreateKartuHutang");

// ─── Dashboard Endpoint ───
// Ringkasan beranda: KPI hari ini, tren 7 hari, metode bayar, produk
// terlaris, transaksi terbaru, dan peringatan stok dari data sebenarnya.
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("POST /api/customer -> id={IdCustomer}", request.IdCustomer);

    var result = await service.CreateAsync(request);
    // Kode bisa otomatis dibuat server; pakai kode hasil (bukan dari body)
    // untuk header Location.
    return MapCustomerSaveResult(result,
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
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("PUT /api/customer/{IdCustomer}", id);

    var result = await service.UpdateAsync(id, request);
    return MapCustomerSaveResult(result);
})
.WithName("UpdateCustomer");

app.MapDelete("/api/customer/{id}", async (
    string id,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    ICustomerService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadSessionToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/customer/{IdCustomer}", id);

    var result = await service.DeleteAsync(id);
    return MapCustomerSaveResult(result);
})
.WithName("DeleteCustomer");

app.Run();

/// <summary>
/// Memetakan hasil simpan penjualan ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapPenjualanSaveResult(PenjualanSaveResult result)
{
    return result.Status switch
    {
        PenjualanSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
        PenjualanSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        PenjualanSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        PenjualanSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan pembelian ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapPembelianSaveResult(PembelianSaveResult result)
{
    return result.Status switch
    {
        PembelianSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
        PembelianSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        PembelianSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        PembelianSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan kartu hutang ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapKartuHutangSaveResult(KartuHutangSaveResult result)
{
    return result.Status switch
    {
        KartuHutangSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
        KartuHutangSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        KartuHutangSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        KartuHutangSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan kartu stok ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapKartuStokSaveResult(KartuStokSaveResult result)
{
    return result.Status switch
    {
        KartuStokSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
        KartuStokSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        KartuStokSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        KartuStokSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan jenis bayar ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapJenisBayarSaveResult(JenisBayarSaveResult result)
{
    return result.Status switch
    {
        JenisBayarSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),

        JenisBayarSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        JenisBayarSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        JenisBayarSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan master barang ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapSaveResult(MasterBarangSaveResult result, string? createdKode = null)
{
    return result.Status switch
    {
        MasterBarangSaveStatus.Ok => createdKode == null
            ? Results.Ok(new { message = "Tersimpan" })
            : Results.Created($"/api/master-barang/{Uri.EscapeDataString(createdKode)}", new { message = "Tersimpan" }),

        MasterBarangSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        MasterBarangSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        MasterBarangSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan supplier ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapSupplierSaveResult(SupplierSaveResult result, string? createdId = null)
{
    return result.Status switch
    {
        SupplierSaveStatus.Ok => createdId == null
            ? Results.Ok(new { message = "Tersimpan" })
            : Results.Created($"/api/supplier/{Uri.EscapeDataString(createdId)}", new { message = "Tersimpan" }),

        SupplierSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        SupplierSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        SupplierSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan customer ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapCustomerSaveResult(CustomerSaveResult result, string? createdId = null)
{
    return result.Status switch
    {
        CustomerSaveStatus.Ok => createdId == null
            ? Results.Ok(new { message = "Tersimpan" })
            : Results.Created($"/api/customer/{Uri.EscapeDataString(createdId)}", new { message = "Tersimpan" }),

        CustomerSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        CustomerSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        CustomerSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Memetakan hasil simpan operator ke respons HTTP
/// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
/// </summary>
static IResult MapOperatorSaveResult(OperatorSaveResult result, string? createdId = null)
{
    return result.Status switch
    {
        OperatorSaveStatus.Ok => createdId == null
            ? Results.Ok(new { message = "Tersimpan" })
            : Results.Created($"/api/operator/{Uri.EscapeDataString(createdId.Trim())}", new { message = "Tersimpan" }),

        OperatorSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
        OperatorSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
        OperatorSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
        _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
            statusCode: StatusCodes.Status500InternalServerError)
    };
}

/// <summary>
/// Membuat respons error login berisi status perlindungan (captcha/pinalti).
/// </summary>
static LoginErrorResponse BuildLoginError(string error, LoginProtectionStatus protection) => new()
{
    Error = error,
    RequiresCaptcha = protection.RequiresCaptcha,
    Captcha = protection.Captcha,
    RetryAfterSeconds = protection.RetryAfterSeconds,
    LockedUntil = protection.LockedUntil,
    FailedAttempts = protection.FailedAttempts
};

/// <summary>
/// Format durasi pinalti untuk pesan error (detik atau menit).
/// </summary>
static string FormatPenaltyDuration(int seconds)
{
    if (seconds >= 60 && seconds % 60 == 0)
        return $"{seconds / 60} menit";

    return $"{seconds} detik";
}

static string GetClientPartitionKey(HttpContext context) =>
    context.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "unknown";

static CookieOptions CreateAuthCookieOptions(DateTimeOffset expiresAt) => new()
{
    HttpOnly = true,
    Secure = true,
    SameSite = SameSiteMode.None,
    Path = "/",
    Expires = expiresAt
};

static string? ReadSessionToken(HttpRequest request)
{
    if (request.Cookies.TryGetValue(AuthCookieName, out var cookieToken)
        && !string.IsNullOrWhiteSpace(cookieToken))
        return cookieToken;

    var header = request.Headers.Authorization.ToString();
    const string prefix = "Bearer ";
    if (string.IsNullOrWhiteSpace(header) || !header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        return null;

    var token = header[prefix.Length..].Trim();
    return string.IsNullOrWhiteSpace(token) ? null : token;
}
