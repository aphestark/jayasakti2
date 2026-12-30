using JayaSakti.Contracts;
using Backend.Models;
using Backend.Services;
using Backend.Middleware;
using Backend.Endpoints;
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
            partitionKey: EndpointHelpers.GetClientPartitionKey(context),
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
app.MapBarangEndpoints();
app.MapSalesEndpoints();
app.MapRetailSalesEndpoints();
app.MapOperatorEndpoints();
app.MapSettingsEndpoints();
app.MapPrintEndpoints();
app.MapMasterBarangEndpoints();
app.MapSupplierEndpoints();
app.MapJenisBayarEndpoints();
app.MapStockEndpoints();
app.MapPurchasingEndpoints();
app.MapDebtEndpoints();
app.MapDashboardEndpoints();
app.MapCustomerEndpoints();

app.Run();


