using Microsoft.AspNetCore.Components.Web;
using Syncfusion.Blazor;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.Authorization;
using WebApp;
using WebApp.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddSyncfusionBlazor();

Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense("Ngo9BigBOggjHTQxAR8/V1JCaF5cX2tCd1p/TH5YfUNzdUVEY1ZUTXxaS1ZhSXxVd0dhW39bdXNRRmVbWEV9XEQ=");

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// HttpClient ke origin WebApp sendiri (aset statis).
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// Client khusus API Backend. Dibungkus class tersendiri agar tidak bertabrakan
// dengan registrasi HttpClient di atas (dua AddScoped<HttpClient> akan saling
// menimpa dan salah satu base address hilang).
// Singleton: hanya membungkus HttpClient tanpa state, dan diperlukan oleh
// StoreSettings yang singleton.
builder.Services.AddSingleton<BackendApiClient>();

// Autentikasi berbasis token sesi (tanpa JWT, tanpa secret di sisi client).
builder.Services.AddAuthorizationCore();
// Singleton: tidak menyimpan state, hanya pembungkus IJSRuntime (juga singleton
// di WASM). Harus singleton agar bisa dipakai StoreSettings yang singleton.
builder.Services.AddSingleton<BrowserStorage>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<WebApp.Services.MasterBarangService>();
builder.Services.AddScoped<WebApp.Services.BarangService>();
builder.Services.AddScoped<WebApp.Services.PenjualanService>();
builder.Services.AddScoped<PrintService>();
builder.Services.AddScoped<WebApp.Services.SupplierService>();
builder.Services.AddScoped<WebApp.Services.OperatorService>();
builder.Services.AddScoped<WebApp.Services.JenisBayarService>();
builder.Services.AddScoped<WebApp.Services.CustomerService>();
builder.Services.AddScoped<WebApp.Services.DashboardService>();
builder.Services.AddScoped<WebApp.Services.KartuStokService>();
builder.Services.AddScoped<WebApp.Services.PembelianService>();
builder.Services.AddScoped<WebApp.Services.KartuHutangService>();
builder.Services.AddScoped<AuthenticationStateProvider, TokenAuthenticationStateProvider>();

// Identitas toko/aplikasi (nama toko bisa diubah dari halaman Pengaturan).
// Singleton: di Blazor WASM berarti per-tab, sehingga semua komponen melihat
// nilai yang sama saat nama toko diubah.
builder.Services.AddSingleton<StoreSettings>();

// Catatan: StoreSettings dimuat lazily dari OnInitializedAsync komponen
// (bukan di sini), karena JS interop belum tersedia sebelum RunAsync.
await builder.Build().RunAsync();
