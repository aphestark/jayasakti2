namespace JayaSakti.Contracts;

/// <summary>
/// Tantangan captcha penjumlahan yang dibuat server.
/// </summary>
public class CaptchaChallenge
{
    public string Id { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
}

/// <summary>
/// Status perlindungan login (captcha dan pinalti) untuk satu user id.
/// </summary>
public class LoginProtectionStatus
{
    public bool RequiresCaptcha { get; set; }

    /// <summary>Captcha baru bila RequiresCaptcha bernilai true.</summary>
    public CaptchaChallenge? Captcha { get; set; }

    /// <summary>Sisa waktu pinalti dalam detik. 0 bila tidak sedang dipinalti.</summary>
    public int RetryAfterSeconds { get; set; }

    /// <summary>Waktu berakhirnya pinalti (UTC). Null bila tidak dipinalti.</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    /// <summary>Jumlah percobaan login gagal yang tercatat.</summary>
    public int FailedAttempts { get; set; }
}

/// <summary>
/// Respons error login WebApp: pesan error + status perlindungan login.
/// </summary>
public class LoginErrorResponse : LoginProtectionStatus
{
    public string Error { get; set; } = string.Empty;
}
