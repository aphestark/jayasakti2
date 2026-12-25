var builder = DistributedApplication.CreateBuilder(args);

// ── Backend: ASP.NET Core API ──────────────────────────────────────────────
// Port tetap 5134 supaya sama dengan default lama di MobileApps
// (localhost:5134) dan launchSettings Backend.
// Database tetap database MySQL eksternal dari appsettings.json Backend,
// jadi tidak ada resource database lokal di sini.
var appKey = builder.Configuration["AppSecurity:AppKey"]
    ?? throw new InvalidOperationException("AppSecurity:AppKey must be configured for AppHost.");
var backend = builder.AddDotnetProject("backend", "../Backend/Backend.csproj")
    .WithEnvironment("AppSecurity__AppKey", appKey)
    .WithHttpEndpoint(port: 5134, name: "http");

// ── MobileApps: MAUI Blazor ────────────────────────────────────────────────
// WithReference membuat Aspire menyuntikkan endpoint backend sebagai
// environment variable Services__backend__http__0 ke proses MobileApps.
// Helper BackendUrl.Resolve() di MobileApps membaca variabel itu,
// jadi tidak perlu lagi mengetik IP server secara manual saat jalan
// lewat AppHost. IP yang disimpan user di halaman Login tetap menang.
builder.AddDotnetProject("mobileapps", "../MobileApps/MobileApps.csproj")
    .WithReference(backend);

// ── WebApp: Blazor WebAssembly Standalone ─────────────────────────────────
// Sama seperti MobileApps: WithReference menyuntikkan endpoint backend
// sebagai environment variable Services__backend__http__0.
builder.AddDotnetProject("webapp", "../WebApp/WebApp.csproj")
    .WithReference(backend);

builder.Build().Run();
