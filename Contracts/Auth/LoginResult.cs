namespace JayaSakti.Contracts;

/// <summary>
/// Response hasil login (tanpa token). Dipakai endpoint login lama
/// /api/operator/login yang dipakai MobileApps.
/// </summary>
public class LoginResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public OperatorInfo? Data { get; set; }
}
