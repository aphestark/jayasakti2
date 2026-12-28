using Backend.Services;
using JayaSakti.Contracts;
using Xunit;

namespace Unit;

public class CustomerValidatorTests
{
    private static CustomerRequest ValidRequest() => new()
    {
        IdCustomer = "CS20260001",
        Nama = "DAVID",
        Alamat = "Jl. Madiun No. 1",
        Telp = "08123456789"
    };

    [Fact]
    public void ValidRequest_ReturnsNull()
    {
        var error = CustomerValidator.Validate(ValidRequest(), isUpdate: false);
        Assert.Null(error);
    }

    [Fact]
    public void ValidUpdate_ReturnsNull()
    {
        var error = CustomerValidator.Validate(ValidRequest(), isUpdate: true);
        Assert.Null(error);
    }

    [Fact]
    public void EmptyIdOnCreate_IsAllowed()
    {
        // Kode kosong saat tambah = dibuat otomatis oleh server.
        var req = ValidRequest();
        req.IdCustomer = "   ";

        var error = CustomerValidator.Validate(req, isUpdate: false);
        Assert.Null(error);
    }

    [Fact]
    public void EmptyIdOnUpdate_IsRejected()
    {
        var req = ValidRequest();
        req.IdCustomer = "   ";

        var error = CustomerValidator.Validate(req, isUpdate: true);
        Assert.NotNull(error);
        Assert.Contains("Kode customer", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EmptyNama_IsRejected()
    {
        var req = ValidRequest();
        req.Nama = "";

        var error = CustomerValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("Nama customer", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IdTooLong_IsRejected()
    {
        var req = ValidRequest();
        req.IdCustomer = new string('C', 51);

        var error = CustomerValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("50", error);
    }

    [Fact]
    public void IdWithSlash_IsRejected()
    {
        var req = ValidRequest();
        req.IdCustomer = "CS/0001";

        var error = CustomerValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
    }

    [Fact]
    public void FieldTooLong_IsRejected()
    {
        var req = ValidRequest();
        req.Alamat = new string('A', 256);

        var error = CustomerValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("Alamat", error);
    }

    [Fact]
    public void TelpTooLong_IsRejected()
    {
        var req = ValidRequest();
        req.Telp = new string('0', 256);

        var error = CustomerValidator.Validate(req, isUpdate: false);
        Assert.NotNull(error);
        Assert.Contains("Telepon", error);
    }

    [Fact]
    public void NullRequest_IsRejected()
    {
        var error = CustomerValidator.Validate(null, isUpdate: false);
        Assert.NotNull(error);
    }
}
