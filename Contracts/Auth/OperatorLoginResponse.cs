namespace JayaSakti.Contracts;

/// <summary>
/// Response login untuk WebApp, termasuk token sesi.
/// Token dikirim balik sebagai header "Authorization: Bearer &lt;token&gt;".
/// </summary>
public class OperatorLoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;

    /// <summary>Token sesi opaque. Simpan di sisi client, kirim sebagai Bearer token.</summary>
    public string? Token { get; set; }

    /// <summary>Waktu kedaluwarsa token (UTC).</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public OperatorInfo? Data { get; set; }
}
