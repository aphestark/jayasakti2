using JayaSakti.Contracts;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddDbContext<rapi_dbContext>(
    options => options.UseMySql(builder.Configuration.GetConnectionString("DefaultConnection"), 
    new MariaDbServerVersion(new Version(10, 11, 0))));

// Register application services
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IBarangService, BarangService>();
builder.Services.AddScoped<IMasterBarangService, MasterBarangService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IPenjualanService, PenjualanService>();
builder.Services.AddScoped<IJualRetailService, JualRetailService>();
builder.Services.AddScoped<IOperatorService, OperatorService>();
// Sesi login operator untuk WebApp (token opaque di IMemoryCache).
builder.Services.AddSingleton<IAuthSessionStore, AuthSessionStore>();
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
            .AllowAnyMethod();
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
    IPenjualanService penjualanService,
    ILogger<Program> logger) =>
{
    logger.LogDebug("POST /api/penjualan -> invoice={Invoice}, items={ItemCount}",
        request.Invoice, request.Details?.Count ?? 0);

    if (string.IsNullOrWhiteSpace(request.Invoice))
        return Results.BadRequest(new { error = "Invoice tidak boleh kosong" });

    if (request.Details == null || request.Details.Count == 0)
        return Results.BadRequest(new { error = "Minimal harus ada 1 detail item" });

    var result = await penjualanService.CreateAsync(request);
    return Results.Created($"/api/penjualan/{result.Invoice}", result);
})
.WithName("CreatePenjualan");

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
    ILogger<Program> logger) =>
{
    logger.LogDebug("POST /api/operator/auth/login -> userId={UserId}", request.UserId);

    if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest(new { error = "User id dan sandi tidak boleh kosong" });

    var result = await operatorService.LoginOperatorAsync(request.UserId, request.Password);

    if (!result.Success || result.Data == null)
        return Results.Json(new { error = result.Message }, statusCode: StatusCodes.Status401Unauthorized);

    var (token, expiresAt) = sessions.CreateSession(result.Data);

    return Results.Ok(new OperatorLoginResponse
    {
        Success = true,
        Message = result.Message,
        Token = token,
        ExpiresAt = expiresAt,
        Data = result.Data
    });
})
.WithName("AuthLoginOperator");

/// <summary>
/// Mengembalikan data operator pemilik token. Dipakai WebApp untuk memastikan
/// sesi di localStorage masih valid sebelum menampilkan halaman terproteksi.
/// </summary>
app.MapGet("/api/operator/auth/me", (HttpRequest request, IAuthSessionStore sessions) =>
{
    var token = ReadBearerToken(request);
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
    sessions.RemoveSession(ReadBearerToken(request));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
/// Kode baru ditambah, kode yang sudah ada diperbarui.
/// </summary>
app.MapPost("/api/master-barang/import", async (
    IFormFile file,
    HttpRequest httpRequest,
    IAuthSessionStore sessions,
    IMasterBarangService service,
    ILogger<Program> logger) =>
{
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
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
    var operatorInfo = sessions.GetSession(ReadBearerToken(httpRequest));
    if (operatorInfo == null)
        return Results.Json(new { error = "Sesi tidak valid atau sudah kedaluwarsa" },
            statusCode: StatusCodes.Status401Unauthorized);

    logger.LogDebug("DELETE /api/supplier/{IdSupplier}", id);

    var result = await service.DeleteAsync(id);
    return MapSupplierSaveResult(result);
})
.WithName("DeleteSupplier");

app.Run();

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
/// Membaca token dari header "Authorization: Bearer &lt;token&gt;".
/// </summary>
static string? ReadBearerToken(HttpRequest request)
{
    var header = request.Headers.Authorization.ToString();
    const string prefix = "Bearer ";

    if (string.IsNullOrWhiteSpace(header) || !header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        return null;

    var token = header[prefix.Length..].Trim();
    return string.IsNullOrWhiteSpace(token) ? null : token;
}
