using JayaSakti.Contracts;
using System.Text.Json;
using Xunit;

namespace JayaSakti.Tests;

/// <summary>
/// Menguji kontrak bersama yang dipakai Backend, WebApp dan MobileApps.
/// Fokus: perilaku serialisasi JSON (yang menentukan apakah API kompatibel
/// dengan client) dan logika turunan pada DTO.
/// </summary>
public class ContractsTests
{
    private static readonly JsonSerializerOptions WebDefaults = new(JsonSerializerDefaults.Web);

    [Fact]
    public void StoreInfo_RoundTrips_ThroughJson()
    {
        var original = new StoreInfo
        {
            StoreName = "Jaya Sakti 2",
            Tagline = "Panel Administrasi",
            UpdatedAt = new DateTimeOffset(2026, 12, 19, 2, 42, 57, TimeSpan.Zero)
        };

        var json = JsonSerializer.Serialize(original, WebDefaults);
        var back = JsonSerializer.Deserialize<StoreInfo>(json, WebDefaults);

        Assert.NotNull(back);
        Assert.Equal(original.StoreName, back!.StoreName);
        Assert.Equal(original.Tagline, back.Tagline);
        Assert.Equal(original.UpdatedAt, back.UpdatedAt);
    }

    [Fact]
    public void StoreInfo_Json_UsesCamelCase_SoBrowserClientCanReadIt()
    {
        var json = JsonSerializer.Serialize(
            new StoreInfo { StoreName = "Jaya Sakti 2" }, WebDefaults);

        // WebApp membaca properti camelCase; kalau ini berubah, front-end rusak.
        Assert.Contains("\"storeName\"", json);
    }

    [Theory]
    [InlineData(1, "Grosir")]
    [InlineData(2, "Retail")]
    [InlineData(3, "Semua")]
    [InlineData(null, "-")]
    [InlineData(99, "-")]
    public void OperatorInfo_AreaLabel_MapsAreaTran(int? area, string expected)
    {
        // AreaTran bertipe sbyte? (sesuai kolom tinyint di DB).
        var info = new OperatorInfo
        {
            UserId = "master",
            AreaTran = area.HasValue ? (sbyte)area.Value : null
        };

        Assert.Equal(expected, info.AreaLabel);
    }

    [Fact]
    public void OperatorLoginResponse_DefaultsToEmptyStrings_NotNull()
    {
        var response = new OperatorLoginResponse();

        Assert.False(response.Success);
        Assert.Equal(string.Empty, response.Message);
        Assert.Null(response.Token);
        Assert.Null(response.Data);
    }

    [Fact]
    public void LoginRequest_DefaultsToEmptyStrings_NotNull()
    {
        var request = new LoginRequest();

        Assert.Equal(string.Empty, request.UserId);
        Assert.Equal(string.Empty, request.Password);
    }

    [Fact]
    public void PagedResult_ComputesTotalPagesAndFlags()
    {
        var page = new PagedResult<BarangSearchResult>
        {
            Page = 1,
            PageSize = 20,
            TotalCount = 45,
            Items = new List<BarangSearchResult>()
        };

        Assert.Equal(3, page.TotalPages);
        Assert.False(page.HasPrevious);
        Assert.True(page.HasNext);
    }

    [Fact]
    public void PagedResult_LastPage_HasNoNext()
    {
        var page = new PagedResult<BarangSearchResult>
        {
            Page = 3,
            PageSize = 20,
            TotalCount = 45
        };

        Assert.True(page.HasPrevious);
        Assert.False(page.HasNext);
    }

    [Fact]
    public void CreateJualRetailRequest_HasSafeDefaultsForPos()
    {
        var request = new CreateJualRetailRequest();

        Assert.Equal("C2007001", request.IdCustomer);
        Assert.Equal("SL009", request.KodeSales);
        Assert.Empty(request.Details);
    }

    [Fact]
    public void CreatePenjualanRequest_HasSafeDefaults()
    {
        var request = new CreatePenjualanRequest();

        Assert.Equal("C2007001", request.IdCustomer);
        Assert.Empty(request.Details);
    }

    [Fact]
    public void BarangSearchResult_Details_InitializedNotEmpty()
    {
        var result = new BarangSearchResult();

        Assert.NotNull(result.Details);
        Assert.Empty(result.Details);
    }

    [Fact]
    public void BarangDetailDto_HargaUntuk_PakaiQtyBreak_TakesHighestMinQtyThatFits()
    {
        // Harga per qty: 1..9 -> 1000, 10..49 -> 950, >=50 -> 900
        var detail = new BarangDetailDto
        {
            Satuan = "PCS",
            Harga = 1000m,
            PakaiHargaQty = 1,
            HargaQty = new List<BarangHargaQtyDto>
            {
                new() { MinQty = 1, Harga = 1000m },
                new() { MinQty = 10, Harga = 950m },
                new() { MinQty = 50, Harga = 900m }
            }
        };

        Assert.Equal(1000m, detail.HargaUntuk(1));
        Assert.Equal(1000m, detail.HargaUntuk(9));
        Assert.Equal(950m, detail.HargaUntuk(10));
        Assert.Equal(950m, detail.HargaUntuk(49));
        Assert.Equal(900m, detail.HargaUntuk(50));
        Assert.Equal(900m, detail.HargaUntuk(500));
    }

    [Fact]
    public void BarangDetailDto_HargaUntuk_QtyBreakNull_FallsBackToSatuanPrice()
    {
        // Baris qty break tanpa harga memakai harga satuan.
        var detail = new BarangDetailDto
        {
            Satuan = "PCS",
            Harga = 1000m,
            PakaiHargaQty = 1,
            HargaQty = new List<BarangHargaQtyDto>
            {
                new() { MinQty = 1, Harga = 1000m },
                new() { MinQty = 10, Harga = null }
            }
        };

        Assert.Equal(1000m, detail.HargaUntuk(20));
    }

    [Fact]
    public void BarangDetailDto_HargaUntuk_NoQtyBreakFlag_UsesSatuanPrice()
    {
        var detail = new BarangDetailDto
        {
            Satuan = "PCS",
            Harga = 1000m,
            PakaiHargaQty = 0,
            HargaQty = new List<BarangHargaQtyDto>
            {
                new() { MinQty = 10, Harga = 950m }
            }
        };

        Assert.Equal(1000m, detail.HargaUntuk(100));
    }

    [Fact]
    public void BarangDetailDto_HargaUntuk_QtyBelowSmallestTier_UsesSatuanPrice()
    {
        var detail = new BarangDetailDto
        {
            Satuan = "PCS",
            Harga = 1000m,
            PakaiHargaQty = 1,
            HargaQty = new List<BarangHargaQtyDto>
            {
                new() { MinQty = 10, Harga = 950m }
            }
        };

        Assert.Equal(1000m, detail.HargaUntuk(5));
    }
}
