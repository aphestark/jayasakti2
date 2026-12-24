using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace JayaSakti.Tests.Integration;

/// <summary>
/// Integration test untuk AppSettingService terhadap database sungguhan
/// (rapi_db). Membuktikan bahwa identitas toko benar-benar tersimpan dan
/// terbaca dari tabel app_setting — bukan hanya di localStorage.
///
/// Tes bersifat self-contained: nilai asli diambil dulu, lalu dikembalikan
/// (try/finally) sehingga data produksi tidak berubah setelah tes.
/// </summary>
public class AppSettingServiceTests : IAsyncLifetime
{
    private const string TestStoreName = "Jaya Sakti 2 TEST";

    private rapi_dbContext _db = null!;
    private AppSettingService _service = null!;
    private IConfiguration _configuration = null!;

    public Task InitializeAsync()
    {
        _configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "Connection string 'DefaultConnection' tidak ditemukan untuk integration test.");

        var options = new DbContextOptionsBuilder<rapi_dbContext>()
            .UseMySql(connectionString,
                new MariaDbServerVersion(new Version(10, 11, 18)))
            .Options;

        _db = new rapi_dbContext(options);
        _service = new AppSettingService(_db, new MemoryCache(new MemoryCacheOptions()),
            NullLogger<AppSettingService>.Instance);

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task GetStoreAsync_ReturnsSeededValueFromDatabase()
    {
        var info = await _service.GetStoreAsync();

        Assert.False(string.IsNullOrWhiteSpace(info.StoreName));
        Assert.False(string.IsNullOrWhiteSpace(info.Tagline));

        // Nilai yang kita seed saat membuat tabel.
        Assert.Equal("Jaya Sakti 2", info.StoreName);
        Assert.Equal("Panel Administrasi", info.Tagline);
    }

    [Fact]
    public async Task UpdateStoreAsync_PersistsToDatabase_AndIsReadBack()
    {
        var original = await _service.GetStoreAsync();

        try
        {
            var saved = await _service.UpdateStoreAsync(TestStoreName, "Tagline Uji");
            Assert.True(saved);

            // 1) Dibaca lewat service (cache sudah di-invalidate).
            var afterSave = await _service.GetStoreAsync();
            Assert.Equal(TestStoreName, afterSave.StoreName);
            Assert.Equal("Tagline Uji", afterSave.Tagline);

            // 2) Dibaca langsung dari tabel — bukti nilai benar-benar di DB,
            //    bukan hanya tersimpan di cache memori.
            var row = await _db.app_setting.AsNoTracking()
                .FirstOrDefaultAsync(s => s.setting_key == AppSettingService.StoreNameKey);

            Assert.NotNull(row);
            Assert.Equal(TestStoreName, row!.setting_value);
        }
        finally
        {
            // Selalu kembalikan nilai semula agar data produksi tidak berubah.
            await _service.UpdateStoreAsync(original.StoreName, original.Tagline);
        }
    }

    [Fact]
    public async Task UpdateStoreAsync_EmptyName_IsRejected()
    {
        var saved = await _service.UpdateStoreAsync("   ", "Tagline");

        Assert.False(saved);
    }

    [Fact]
    public async Task UpdateStoreAsync_EmptyTagline_FallsBackToDefault()
    {
        var original = await _service.GetStoreAsync();

        try
        {
            await _service.UpdateStoreAsync("Jaya Sakti 2", "   ");

            var afterSave = await _service.GetStoreAsync();
            Assert.Equal(AppSettingService.DefaultTagline, afterSave.Tagline);
        }
        finally
        {
            await _service.UpdateStoreAsync(original.StoreName, original.Tagline);
        }
    }

    [Fact]
    public async Task GetStoreAsync_SetsUpdatedAt()
    {
        var info = await _service.GetStoreAsync();

        Assert.NotNull(info.UpdatedAt);
    }
}
