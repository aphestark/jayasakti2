namespace JayaSakti.Contracts;

/// <summary>
/// Request body untuk login operator.
/// </summary>
public class LoginRequest
{
    public string UserId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Id captcha dari server (wajib setelah 1x login gagal di WebApp).</summary>
    public string? CaptchaId { get; set; }

    /// <summary>Jawaban captcha penjumlahan (wajib setelah 1x login gagal di WebApp).</summary>
    public string? CaptchaAnswer { get; set; }
}
