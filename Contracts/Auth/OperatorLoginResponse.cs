namespace JayaSakti.Contracts;

/// <summary>
/// Response login untuk WebApp. Token sesi dikirim melalui cookie HttpOnly.
/// </summary>
public class OperatorLoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;

    /// <summary>Selalu kosong; token sesi disimpan Backend dalam cookie HttpOnly.</summary>
    public string? Token { get; set; }

    /// <summary>Waktu kedaluwarsa token (UTC).</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public OperatorInfo? Data { get; set; }
}
