namespace JayaSakti.Contracts;

/// <summary>
/// Request body untuk login operator.
/// </summary>
public class LoginRequest
{
    public string UserId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
