using JayaSakti.Contracts;
using System.Net.Http.Json;
using System.Text.Json;

namespace WebApp.Services;

/// <summary>
/// Memanggil endpoint autentikasi operator; cookie sesi HttpOnly tetap dikelola browser.
/// Hanya data profil nonrahasia yang disimpan di localStorage.
///
/// Backend menerbitkan token opaque; WebApp tidak pernah menyimpan password
/// dan tidak memverifikasi hash MD5 sendiri â€” validasi hanya di server.
/// </summary>
public class AuthService
{
    public const string UserKey = "auth.user";
    public const string ProfileKey = "auth.profile";
    public const string ExpiresKey = "auth.expires";

    private readonly HttpClient _http;
    private readonly BrowserStorage _storage;

    public AuthService(BackendApiClient apiClient, BrowserStorage storage)
    {
        _http = apiClient.Http;
        _storage = storage;
    }

    /// <summary>
    /// Login ke Backend. Hasil berisi status sukses/error beserta info
    /// perlindungan login (captcha dan pinalti) dari server.
    /// </summary>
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
                // 400/401/429 dari Backend berisi error + status captcha/pinalti.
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

    /// <summary>
    /// Mengambil status perlindungan login (wajib captcha / pinalti) untuk user id.
    /// Null bila server tidak bisa dihubungi.
    /// </summary>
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

    /// <summary>
    /// Memvalidasi sesi cookie setelah login atau saat aplikasi dimulai.
    /// </summary>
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

    /// <summary>Logout: hapus token di server (best-effort) dan di browser.</summary>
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

    /// <summary>Menghapus semua data sesi di browser.</summary>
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

/// <summary>
/// Hasil percobaan login beserta status perlindungan dari server.
/// </summary>
public class LoginAttemptResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public bool RequiresCaptcha { get; init; }
    public CaptchaChallenge? Captcha { get; init; }
    public int RetryAfterSeconds { get; init; }
    public DateTimeOffset? LockedUntil { get; init; }
}
