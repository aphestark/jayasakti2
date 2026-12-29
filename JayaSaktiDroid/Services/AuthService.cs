using JayaSakti.Contracts;
using System.Net.Http.Json;
using System.Text.Json;

namespace JayaSaktiDroid.Services;

/// <summary>
/// Memanggil endpoint autentikasi operator; cookie sesi HttpOnly dikelola
/// HttpClientHandler. Hanya data profil nonrahasia yang disimpan di Preferences.
/// </summary>
public class AuthService
{
    public const string UserKey = "auth.user";
    public const string ProfileKey = "auth.profile";
    public const string ExpiresKey = "auth.expires";

    private readonly HttpClient _http;
    private readonly MauiStorage _storage;

    public AuthService(BackendApiClient apiClient, MauiStorage storage)
    {
        _http = apiClient.Http;
        _storage = storage;
    }

    public async Task<LoginAttemptResult> LoginAsync(
        string userId,
        string password,
        string? captchaId = null,
        string? captchaAnswer = null)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(
                "/api/operator/auth/login",
                new LoginRequest
                {
                    UserId = userId,
                    Password = password,
                    CaptchaId = captchaId,
                    CaptchaAnswer = captchaAnswer
                });

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await TryReadErrorAsync(response);
                return new LoginAttemptResult
                {
                    Error = string.IsNullOrWhiteSpace(errorBody?.Error)
                        ? "User id atau sandi salah"
                        : errorBody!.Error,
                    RequiresCaptcha = errorBody?.RequiresCaptcha ?? false,
                    Captcha = errorBody?.Captcha,
                    RetryAfterSeconds = errorBody?.RetryAfterSeconds ?? 0,
                    LockedUntil = errorBody?.LockedUntil
                };
            }

            var result = await response.Content.ReadFromJsonAsync<OperatorLoginResponse>();
            if (result?.Success != true || result.Data == null)
                return new LoginAttemptResult { Error = "Respons login tidak dikenali" };

            var expiresAt = result.ExpiresAt ?? DateTimeOffset.UtcNow.AddHours(8);

            await _storage.SetAsync(UserKey, result.Data.UserId);
            await _storage.SetAsync(ProfileKey, JsonSerializer.Serialize(result.Data));
            await _storage.SetAsync(ExpiresKey, expiresAt.ToString("O"));

            return new LoginAttemptResult { Success = true };
        }
        catch (HttpRequestException)
        {
            return new LoginAttemptResult
            {
                Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan."
            };
        }
        catch (TaskCanceledException)
        {
            return new LoginAttemptResult { Error = "Koneksi ke server timeout. Coba lagi." };
        }
        catch (Exception ex)
        {
            return new LoginAttemptResult { Error = $"Terjadi kesalahan: {ex.Message}" };
        }
    }

    public async Task<LoginProtectionStatus?> GetLoginStatusAsync(string userId)
    {
        try
        {
            var response = await _http.GetAsync(
                $"/api/operator/auth/login-status?userId={Uri.EscapeDataString(userId)}");

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content.ReadFromJsonAsync<LoginProtectionStatus>();
        }
        catch
        {
            return null;
        }
    }

    public Task<OperatorInfo?> ReadStoredSessionAsync() => RestoreSessionAsync();

    /// <summary>Memvalidasi cookie sesi ke Backend.</summary>
    public async Task<OperatorInfo?> RestoreSessionAsync()
    {
        try
        {
            var response = await _http.GetAsync("/api/operator/auth/me");
            if (!response.IsSuccessStatusCode)
            {
                await ClearAsync();
                return null;
            }

            return await response.Content.ReadFromJsonAsync<OperatorInfo>();
        }
        catch
        {
            return null;
        }
    }

    public async Task LogoutAsync()
    {
        try
        {
            await _http.PostAsync("/api/operator/auth/logout", content: null);
        }
        catch
        {
            // best-effort: sesi di server akan kedaluwarsa sendiri
        }

        await ClearAsync();
    }

    public async Task ClearAsync()
    {
        await _storage.RemoveAsync(UserKey);
        await _storage.RemoveAsync(ProfileKey);
        await _storage.RemoveAsync(ExpiresKey);
    }

    private static async Task<LoginErrorResponse?> TryReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<LoginErrorResponse>();
        }
        catch
        {
            return null;
        }
    }
}

public class LoginAttemptResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public bool RequiresCaptcha { get; init; }
    public CaptchaChallenge? Captcha { get; init; }
    public int RetryAfterSeconds { get; init; }
    public DateTimeOffset? LockedUntil { get; init; }
}
