using Backend.Services;
using JayaSakti.Contracts;
using Xunit;

namespace Unit;

public class MasterBarangValidatorTests
{
    private static MasterBarangRequest ValidRequest() => new()
    {
        KodeBrg = "SM0001",
        NamaBrg = "Semen 50kg",
        Details =
        [
            new MasterBarangDetailRequest
            {
                Satuan = "SAK",
                IsiSatuan = 1,
                SatuanDasar = 1,
                Hpp = 50000,
                Harga = 60000
            }
        ]
    };

    [Fact]
    public void ValidRequest_ReturnsNull()
    {
        var error = MasterBarangValidator.Validate(ValidRequest(), isUpdate: false);
        Assert.Null(error);
    }

    [Fact]
    public void ValidUpdate_ReturnsNull()
    {
        var error = MasterBarangValidator.Validate(ValidRequest(), isUpdate: true);
        Assert.Null(error);
    }

    [Fact]
    public void DuplicateSatuan_DifferentCase_IsRejected()
    {
        var req = ValidRequest();
        req.Details.Add(new MasterBarangDetailRequest
        {
            Satuan = "sak",
            SatuanDasar = 0,
            Harga = 1000
        });

        var error = MasterBarangValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("duplikat", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MultipleSatuanDasar_IsRejected()
    {
        var req = ValidRequest();
        req.Details.Add(new MasterBarangDetailRequest
        {
            Satuan = "DUS",
            IsiSatuan = 40,
            SatuanDasar = 1,
            Harga = 1000
        });

        var error = MasterBarangValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("satuan dasar", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PakaiHargaQty_WithoutRows_IsRejected()
    {
        var req = ValidRequest();
        req.Details[0].PakaiHargaQty = 1;

        var error = MasterBarangValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("harga qty", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DuplicateMinQty_IsRejected()
    {
        var req = ValidRequest();
        req.Details[0].PakaiHargaQty = 1;
        req.Details[0].HargaQty.Add(new BarangHargaQtyDto { MinQty = 10, Harga = 55000 });
        req.Details[0].HargaQty.Add(new BarangHargaQtyDto { MinQty = 10, Harga = 52000 });

        var error = MasterBarangValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("duplikat", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NegativePrice_IsRejected()
    {
        var req = ValidRequest();
        req.Details[0].Harga = -1;

        var error = MasterBarangValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("negatif", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UpdateWithoutKode_IsRejected()
    {
        var req = ValidRequest();
        req.KodeBrg = "";

        var error = MasterBarangValidator.Validate(req, isUpdate: true);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    public void EmptySupplier_IsAllowed(string supplier)
    {
        var req = ValidRequest();
        req.Supplier = supplier;

        Assert.Null(MasterBarangValidator.Validate(req, isUpdate: false));
    }

    [Fact]
    public void NullSupplier_IsAllowed()
    {
        var req = ValidRequest();
        req.Supplier = null!;

        Assert.Null(MasterBarangValidator.Validate(req, isUpdate: false));
    }
}
