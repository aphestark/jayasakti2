using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Text.Json;

namespace jayasakti_android.Services;

public sealed class BackendApiClient
{
    public HttpClient Http { get; }

    public BackendApiClient(IConfiguration configuration)
    {
        var appKey = configuration["AppSecurity:AppKey"];
        if (string.IsNullOrWhiteSpace(appKey))
            throw new InvalidOperationException("AppSecurity:AppKey must be configured.");

        Http = new HttpClient(new CookieCredentialsHandler())
        {
            BaseAddress = new Uri(BackendUrl.Resolve(configuration)),
            Timeout = TimeSpan.FromSeconds(15)
        };
        Http.DefaultRequestHeaders.Add("X-App-Key", appKey);
    }

    internal sealed class CookieCredentialsHandler : DelegatingHandler
    {
        public CookieCredentialsHandler() : base(new HttpClientHandler()) { }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return base.SendAsync(request, cancellationToken);
        }
    }

    // ── Penjualan API helpers ──────────────────────────────────────────

    public async Task<List<JayaSakti.Contracts.BarangSearchResult>?> SearchBarangAsync(string keyword, int maxResults = 50)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                var result = await Http.GetFromJsonAsync<JayaSakti.Contracts.PagedResult<JayaSakti.Contracts.BarangSearchResult>>(
                    $"/api/barang?page=1&pageSize={maxResults}");
                return result?.Items;
            }
            return await Http.GetFromJsonAsync<List<JayaSakti.Contracts.BarangSearchResult>>(
                $"/api/barang/search?keyword={Uri.EscapeDataString(keyword)}&maxResults={maxResults}");
        }
        catch { return null; }
    }

    public async Task<List<JayaSakti.Contracts.CustomerDto>?> BrowseCustomersAsync(string? search = null, int page = 1, int pageSize = 200)
    {
        try
        {
            var result = await Http.GetFromJsonAsync<JayaSakti.Contracts.PagedResult<JayaSakti.Contracts.CustomerDto>>(
                $"/api/customer?search={Uri.EscapeDataString(search ?? string.Empty)}&page={page}&pageSize={pageSize}");
            return result?.Items;
        }
        catch { return null; }
    }

    public async Task<List<JayaSakti.Contracts.JenisBayarDto>?> BrowseJenisBayarAsync(string? search = null, int page = 1, int pageSize = 200)
    {
        try
        {
            var result = await Http.GetFromJsonAsync<JayaSakti.Contracts.PagedResult<JayaSakti.Contracts.JenisBayarDto>>(
                $"/api/jenis-bayar?search={Uri.EscapeDataString(search ?? string.Empty)}&page={page}&pageSize={pageSize}");
            return result?.Items;
        }
        catch { return null; }
    }

    public async Task<bool> CreatePenjualanAsync(JayaSakti.Contracts.CreatePenjualanRequest request)
    {
        try
        {
            var response = await Http.PostAsJsonAsync("/api/penjualan", request);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}

public sealed class AuthService(BackendApiClient api, BrowserStorage storage)
{
    public const string UserKey = "auth.user";
    public const string ProfileKey = "auth.profile";
    public const string ExpiresKey = "auth.expires";

    public async Task<LoginAttemptResult> LoginAsync(string userId, string password, string? captchaId, string? captchaAnswer)
    {
        try
        {
            var response = await api.Http.PostAsJsonAsync("/api/operator/auth/login", new JayaSakti.Contracts.LoginRequest
            {
                UserId = userId, Password = password, CaptchaId = captchaId, CaptchaAnswer = captchaAnswer
            });
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadFromJsonAsync<JayaSakti.Contracts.LoginErrorResponse>();
                return new LoginAttemptResult { Error = error?.Error ?? "User id atau sandi salah.", RequiresCaptcha = error?.RequiresCaptcha ?? false, Captcha = error?.Captcha, RetryAfterSeconds = error?.RetryAfterSeconds ?? 0, LockedUntil = error?.LockedUntil };
            }

            var result = await response.Content.ReadFromJsonAsync<JayaSakti.Contracts.OperatorLoginResponse>();
            if (result?.Success != true || result.Data == null)
                return new LoginAttemptResult { Error = "Respons login tidak dikenali." };

            await storage.SetAsync(UserKey, result.Data.UserId);
            await storage.SetAsync(ProfileKey, JsonSerializer.Serialize(result.Data));
            await storage.SetAsync(ExpiresKey, (result.ExpiresAt ?? DateTimeOffset.UtcNow.AddHours(8)).ToString("O"));
            return new LoginAttemptResult { Success = true };
        }
        catch (HttpRequestException) { return new LoginAttemptResult { Error = "Tidak dapat terhubung ke server. Pastikan Backend berjalan." }; }
        catch (TaskCanceledException) { return new LoginAttemptResult { Error = "Koneksi ke server timeout. Coba lagi." }; }
    }

    public async Task<JayaSakti.Contracts.LoginProtectionStatus?> GetLoginStatusAsync(string userId)
    {
        try { return await api.Http.GetFromJsonAsync<JayaSakti.Contracts.LoginProtectionStatus>($"/api/operator/auth/login-status?userId={Uri.EscapeDataString(userId)}"); }
        catch { return null; }
    }

    public async Task<JayaSakti.Contracts.OperatorInfo?> ReadStoredSessionAsync()
    {
        try { return await api.Http.GetFromJsonAsync<JayaSakti.Contracts.OperatorInfo>("/api/operator/auth/me"); }
        catch { return null; }
    }

    public async Task LogoutAsync()
    {
        try { await api.Http.PostAsync("/api/operator/auth/logout", null); } catch { }
        await storage.RemoveAsync(UserKey); await storage.RemoveAsync(ProfileKey); await storage.RemoveAsync(ExpiresKey);
    }
}

public sealed class LoginAttemptResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public bool RequiresCaptcha { get; init; }
    public JayaSakti.Contracts.CaptchaChallenge? Captcha { get; init; }
    public int RetryAfterSeconds { get; init; }
    public DateTimeOffset? LockedUntil { get; init; }
}