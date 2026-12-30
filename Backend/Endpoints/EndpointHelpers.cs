using Backend.Models;
using Backend.Services;
using JayaSakti.Contracts;
using Microsoft.AspNetCore.Http;

namespace Backend.Endpoints;

public static class EndpointHelpers
{
    public const string AuthCookieName = "jayasakti.session";

    /// <summary>
    /// Memetakan hasil simpan penjualan ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapPenjualanSaveResult(PenjualanSaveResult result)
    {
        return result.Status switch
        {
            PenjualanSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
            PenjualanSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            PenjualanSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            PenjualanSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan pembelian ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapPembelianSaveResult(PembelianSaveResult result)
    {
        return result.Status switch
        {
            PembelianSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
            PembelianSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            PembelianSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            PembelianSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan kartu hutang ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapKartuHutangSaveResult(KartuHutangSaveResult result)
    {
        return result.Status switch
        {
            KartuHutangSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
            KartuHutangSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            KartuHutangSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            KartuHutangSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan kartu stok ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapKartuStokSaveResult(KartuStokSaveResult result)
    {
        return result.Status switch
        {
            KartuStokSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),
            KartuStokSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            KartuStokSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            KartuStokSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan jenis bayar ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapJenisBayarSaveResult(JenisBayarSaveResult result)
    {
        return result.Status switch
        {
            JenisBayarSaveStatus.Ok => Results.Ok(new { message = "Tersimpan" }),

            JenisBayarSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            JenisBayarSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            JenisBayarSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan master barang ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapSaveResult(MasterBarangSaveResult result, string? createdKode = null)
    {
        return result.Status switch
        {
            MasterBarangSaveStatus.Ok => createdKode == null
                ? Results.Ok(new { message = "Tersimpan" })
                : Results.Created($"/api/master-barang/{Uri.EscapeDataString(createdKode)}", new { message = "Tersimpan" }),

            MasterBarangSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            MasterBarangSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            MasterBarangSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan supplier ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapSupplierSaveResult(SupplierSaveResult result, string? createdId = null)
    {
        return result.Status switch
        {
            SupplierSaveStatus.Ok => createdId == null
                ? Results.Ok(new { message = "Tersimpan" })
                : Results.Created($"/api/supplier/{Uri.EscapeDataString(createdId)}", new { message = "Tersimpan" }),

            SupplierSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            SupplierSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            SupplierSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan customer ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapCustomerSaveResult(CustomerSaveResult result, string? createdId = null)
    {
        return result.Status switch
        {
            CustomerSaveStatus.Ok => createdId == null
                ? Results.Ok(new { message = "Tersimpan" })
                : Results.Created($"/api/customer/{Uri.EscapeDataString(createdId)}", new { message = "Tersimpan" }),

            CustomerSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            CustomerSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            CustomerSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Memetakan hasil simpan operator ke respons HTTP
    /// (400 validasi / 404 tidak ada / 409 konflik / 500 gagal).
    /// </summary>
    public static IResult MapOperatorSaveResult(OperatorSaveResult result, string? createdId = null)
    {
        return result.Status switch
        {
            OperatorSaveStatus.Ok => createdId == null
                ? Results.Ok(new { message = "Tersimpan" })
                : Results.Created($"/api/operator/{Uri.EscapeDataString(createdId.Trim())}", new { message = "Tersimpan" }),

            OperatorSaveStatus.ValidationFailed => Results.BadRequest(new { error = result.Error }),
            OperatorSaveStatus.NotFound => Results.NotFound(new { error = result.Error }),
            OperatorSaveStatus.Conflict => Results.Conflict(new { error = result.Error }),
            _ => Results.Json(new { error = string.IsNullOrEmpty(result.Error) ? "Gagal menyimpan data." : result.Error },
                statusCode: StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// Membuat respons error login berisi status perlindungan (captcha/pinalti).
    /// </summary>
    public static LoginErrorResponse BuildLoginError(string error, LoginProtectionStatus protection) => new()
    {
        Error = error,
        RequiresCaptcha = protection.RequiresCaptcha,
        Captcha = protection.Captcha,
        RetryAfterSeconds = protection.RetryAfterSeconds,
        LockedUntil = protection.LockedUntil,
        FailedAttempts = protection.FailedAttempts
    };

    /// <summary>
    /// Format durasi pinalti untuk pesan error (detik atau menit).
    /// </summary>
    public static string FormatPenaltyDuration(int seconds)
    {
        if (seconds >= 60 && seconds % 60 == 0)
            return $"{seconds / 60} menit";

        return $"{seconds} detik";
    }

    public static string GetClientPartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "unknown";

    public static CookieOptions CreateAuthCookieOptions(DateTimeOffset expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.None,
        Path = "/",
        Expires = expiresAt
    };

    public static string? ReadSessionToken(HttpRequest request)
    {
        if (request.Cookies.TryGetValue(AuthCookieName, out var cookieToken)
            && !string.IsNullOrWhiteSpace(cookieToken))
            return cookieToken;

        var header = request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (string.IsNullOrWhiteSpace(header) || !header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var token = header[prefix.Length..].Trim();
        return string.IsNullOrWhiteSpace(token) ? null : token;
    }
}
