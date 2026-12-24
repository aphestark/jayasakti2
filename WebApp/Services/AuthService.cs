using JayaSakti.Contracts;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;

namespace WebApp.Services;

/// <summary>
/// Memanggil endpoint autentikasi operator di Backend dan menyimpan sesi
/// (token + data operator) di localStorage.
///
/// Backend menerbitkan token opaque; WebApp tidak pernah menyimpan password
/// dan tidak memverifikasi hash MD5 sendiri â€” validasi hanya di server.
/// </summary>
public class AuthService
{
    public const string TokenKey = "auth.token";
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
    /// Login ke Backend. Mengembalikan pesan error (null bila berhasil).
    /// </summary>
    public async Task<string?> LoginAsync(string userId, string password)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(
                "/api/operator/auth/login",
                new LoginRequest { UserId = userId, Password = password });

            if (!response.IsSuccessStatusCode)
            {
                // 401 dari Backend berisi { error = "..." }.
                var errorBody = await TryReadErrorAsync(response);
                return errorBody ?? "User id atau sandi salah";
            }

            var result = await response.Content.ReadFromJsonAsync<OperatorLoginResponse>();
            if (result?.Success != true || string.IsNullOrWhiteSpace(result.Token) || result.Data == null)
                return "Respons login tidak dikenali";

            var expiresAt = result.ExpiresAt ?? DateTimeOffset.UtcNow.AddHours(8);

            await _storage.SetAsync(TokenKey, result.Token);
            await _storage.SetAsync(UserKey, result.Data.UserId);
            await _storage.SetAsync(ProfileKey, JsonSerializer.Serialize(result.Data));
            await _storage.SetAsync(ExpiresKey, expiresAt.ToString("O"));

            return null;
        }
        catch (HttpRequestException)
        {
            return "Tidak dapat terhubung ke server. Pastikan Backend berjalan.";
        }
        catch (TaskCanceledException)
        {
            return "Koneksi ke server timeout. Coba lagi.";
        }
        catch (Exception ex)
        {
            return $"Terjadi kesalahan: {ex.Message}";
        }
    }

    /// <summary>
    /// Membaca sesi yang sudah tersimpan di localStorage TANPA memanggil server.
    /// Dipakai tepat setelah login berhasil.
    /// </summary>
    public async Task<OperatorInfo?> ReadStoredSessionAsync()
    {
        var token = await _storage.GetAsync(TokenKey);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var profileJson = await _storage.GetAsync(ProfileKey);
        if (string.IsNullOrWhiteSpace(profileJson))
        {
            // Data lama/parsial: ambil ulang dari server.
            return await RestoreSessionAsync();
        }

        try
        {
            return JsonSerializer.Deserialize<OperatorInfo>(profileJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch
        {
            return await RestoreSessionAsync();
        }
    }

    /// <summary>
    /// Membaca sesi tersimpan dan memvalidasinya ke Backend (/auth/me).
    /// Sesi yang tidak valid dibersihkan.
    /// </summary>
    public async Task<OperatorInfo?> RestoreSessionAsync()
    {
        var token = await _storage.GetAsync(TokenKey);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var expiresRaw = await _storage.GetAsync(ExpiresKey);
        if (!DateTimeOffset.TryParse(expiresRaw, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var expiresAt)
            || expiresAt <= DateTimeOffset.UtcNow)
        {
            await ClearAsync();
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/operator/auth/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                await ClearAsync();
                return null;
            }

            var info = await response.Content.ReadFromJsonAsync<OperatorInfo>();
            if (info == null)
            {
                await ClearAsync();
                return null;
            }

            return info;
        }
        catch
        {
            // Backend tidak terjangkau: jangan hapus sesi, biarkan user memutuskan.
            return null;
        }
    }

    /// <summary>Logout: hapus token di server (best-effort) dan di browser.</summary>
    public async Task LogoutAsync()
    {
        var token = await _storage.GetAsync(TokenKey);

        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/operator/auth/logout");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                await _http.SendAsync(request);
            }
            catch
            {
                // best-effort: sesi di server akan kedaluwarsa sendiri
            }
        }

        await ClearAsync();
    }

    /// <summary>Menghapus semua data sesi di browser.</summary>
    public async Task ClearAsync()
    {
        await _storage.RemoveAsync(TokenKey);
        await _storage.RemoveAsync(UserKey);
        await _storage.RemoveAsync(ProfileKey);
        await _storage.RemoveAsync(ExpiresKey);
    }

    private static async Task<string?> TryReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ErrorResponse>();
            return string.IsNullOrWhiteSpace(body?.Error) ? null : body!.Error;
        }
        catch
        {
            return null;
        }
    }

    private class ErrorResponse
    {
        public string? Error { get; set; }
    }
}
