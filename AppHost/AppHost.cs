var builder = DistributedApplication.CreateBuilder(args);

// ── Backend: ASP.NET Core API ──────────────────────────────────────────────
// Port tetap 5134 supaya sama dengan default lama di MobileApps
// (localhost:5134) dan launchSettings Backend.
// Database tetap database MySQL eksternal dari appsettings.json Backend,
// jadi tidak ada resource database lokal di sini.
// HTTPS dinonaktifkan di development untuk menghindari certificate loading issues di Aspire.
var appKey = builder.Configuration["AppSecurity:AppKey"]
    ?? throw new InvalidOperationException("AppSecurity:AppKey must be configured for AppHost.");
var backend = builder.AddDotnetProject("backend", "../Backend/Backend.csproj")
    .WithEnvironment("AppSecurity__AppKey", appKey)
    .WithEnvironment("ASPNETCORE_URLS", "http://localhost:5134")
    .WithHttpEndpoint(port: 5134, name: "http");


// ── WebApp: Blazor WebAssembly Standalone ─────────────────────────────────
// Sama seperti MobileApps: WithReference menyuntikkan endpoint backend
// sebagai environment variable Services__backend__http__0.
builder.AddDotnetProject("webapp", "../WebApp/WebApp.csproj")
    .WithReference(backend);


builder.Build().Run();
