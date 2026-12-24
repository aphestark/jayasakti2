using Backend.Services;
using JayaSakti.Contracts;
using Xunit;

namespace Unit;

public class SupplierValidatorTests
{
    private static SupplierRequest ValidRequest() => new()
    {
        IdSupplier = "S00001",
        Supplier = "RAPI TEKNIK",
        NoHp = "08123456789",
        Alamat = "Jl. Madiun No. 1",
        Kota = "Madiun",
        Norek = "1234567890",
        Bank = "BCA",
        AtasNama = "Budi",
        Tampil = 1
    };

    [Fact]
    public void ValidRequest_ReturnsNull()
    {
        var error = SupplierValidator.Validate(ValidRequest(), isUpdate: false);
        Assert.Null(error);
    }

    [Fact]
    public void ValidUpdate_ReturnsNull()
    {
        var error = SupplierValidator.Validate(ValidRequest(), isUpdate: true);
        Assert.Null(error);
    }

    [Fact]
    public void EmptyIdOnCreate_IsAllowed()
    {
        // Kode kosong saat tambah = dibuat otomatis oleh server.
        var req = ValidRequest();
        req.IdSupplier = "   ";

        var error = SupplierValidator.Validate(req, isUpdate: false);
        Assert.Null(error);
    }

    [Fact]
    public void EmptyIdOnUpdate_IsRejected()
    {
        var req = ValidRequest();
        req.IdSupplier = "   ";

        var error = SupplierValidator.Validate(req, isUpdate: true);
        Assert.NotNull(error);
        Assert.Contains("Kode supplier", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EmptySupplierName_IsRejected()
    {
        var req = ValidRequest();
        req.Supplier = "";

        var error = SupplierValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("Nama supplier", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IdTooLong_IsRejected()
    {
        var req = ValidRequest();
        req.IdSupplier = new string('S', 51);

        var error = SupplierValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("50", error);
    }

    [Fact]
    public void IdWithSlash_IsRejected()
    {
        var req = ValidRequest();
        req.IdSupplier = "S/0001";

        var error = SupplierValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
    }

    [Fact]
    public void InvalidTampilFlag_IsRejected()
    {
        var req = ValidRequest();
        req.Tampil = 2;

        var error = SupplierValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("tampil", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FieldTooLong_IsRejected()
    {
        var req = ValidRequest();
        req.Alamat = new string('A', 256);

        var error = SupplierValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("Alamat", error);
    }

    [Fact]
    public void NullRequest_IsRejected()
    {
        var error = SupplierValidator.Validate(null, isUpdate: false);
        Assert.NotNull(error);
    }
}
