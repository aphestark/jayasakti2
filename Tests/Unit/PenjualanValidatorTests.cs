using Backend.Services;
using JayaSakti.Contracts;
using Xunit;

namespace JayaSakti.Tests;

public class PenjualanValidatorTests
{
    [Fact]
    public void QtyKeluar_DusIsi4_Qty2_Returns8()
    {
        Assert.Equal(8m, PenjualanValidator.QtyKeluar(2, 4));
    }

    [Fact]
    public void QtyKeluar_IsiSatuanNullOrZero_FallsBackToQty()
    {
        Assert.Equal(3m, PenjualanValidator.QtyKeluar(3, null));
        Assert.Equal(3m, PenjualanValidator.QtyKeluar(3, 0));
        Assert.Equal(3m, PenjualanValidator.QtyKeluar(3, -2));
    }

    [Fact]
    public void Validate_ValidRequest_ReturnsNull()
    {
        var request = BuildValidRequest();

        Assert.Null(PenjualanValidator.Validate(request));
    }

    [Fact]
    public void Validate_BlankInvoice_IsAllowed_BecauseInvoiceGeneratedByServer()
    {
        var request = BuildValidRequest();
        request.Invoice = "   ";

        Assert.Null(PenjualanValidator.Validate(request));
    }

    [Fact]
    public void Validate_NoDetails_ReturnsError()
    {
        var request = BuildValidRequest();
        request.Details.Clear();

        Assert.NotNull(PenjualanValidator.Validate(request));
    }

    [Fact]
    public void Validate_NegativeQty_ReturnsError()
    {
        var request = BuildValidRequest();
        request.Details[0].Qty = -1;

        Assert.NotNull(PenjualanValidator.Validate(request));
    }

    private static CreatePenjualanRequest BuildValidRequest() => new()
    {
        Invoice = "2025010100001",
        TglJual = new DateTime(2025, 1, 1),
        UserId = "admin",
        IdCustomer = "RETAIL",
        KodeSales = "COBA",
        Details =
        [
            new CreatePenjualanDetailRequest
            {
                KodeBrg = "BRG001",
                Qty = 2,
                Satuan = "Dus",
                IsiSatuan = 4,
                Harga = 10000,
                Jumlah = 20000,
                Hpp = 8000
            }
        ]
    };
}
