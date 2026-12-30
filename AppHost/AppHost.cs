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
    .WithHttpEndpoint(name: "http");


// ── WebApp: Blazor WebAssembly Standalone ─────────────────────────────────
// Sama seperti MobileApps: WithReference menyuntikkan endpoint backend
// sebagai environment variable Services__backend__http__0.
builder.AddDotnetProject("webapp", "../WebApp/WebApp.csproj")
    .WithReference(backend);

// ── MAUI: Windows application ───────────────────────────────────────────────
// Registered as an Aspire resource without a ProjectReference because the
// MAUI project targets platform-specific frameworks. Windows runs locally and
// can reach the backend through localhost, so no Android emulator tunnel is needed.
builder.AddMauiProject("jayasakti-android", "../Android/jayasakti-android/jayasakti-android.csproj")
    .AddWindowsDevice()
    .WithReference(backend);


builder.Build().Run();
