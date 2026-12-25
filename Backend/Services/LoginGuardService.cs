using JayaSakti.Contracts;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;

namespace Backend.Services;

/// <summary>
/// Perlindungan login WebApp:
/// - Gagal 1x: login berikutnya wajib menjawab captcha penjumlahan.
/// - Gagal 2x: pinalti tidak bisa login 30 detik.
/// - Gagal 3x: pinalti 10 menit.
/// - Gagal 4x atau lebih: pinalti 60 menit.
/// Status disimpan di memori proses (IMemoryCache) dan direset saat login sukses.
/// </summary>
public interface ILoginGuardService
{
    /// <summary>Status perlindungan saat ini untuk user id (untuk ditampilkan di halaman login).</summary>
    LoginProtectionStatus GetStatus(string? userId);

    /// <summary>Memeriksa apakah percobaan login boleh lanjut (captcha dan pinalti).</summary>
    LoginGuardCheckResult CheckAttempt(string? userId, string? captchaId, string? captchaAnswer);

    /// <summary>Mencatat login gagal dan menerapkan pinalti sesuai jumlah percobaan.</summary>
    LoginProtectionStatus RecordFailure(string? userId);

    /// <summary>Mereset catatan gagal setelah login berhasil.</summary>
    void RecordSuccess(string? userId);
}

public enum LoginGuardCheckStatus
{
    Allowed,
    CaptchaRequired,
    CaptchaInvalid,
    Locked
}

public class LoginGuardCheckResult
{
    public LoginGuardCheckStatus Status { get; init; }
    public LoginProtectionStatus Protection { get; init; } = new();
}

public class LoginGuardService : ILoginGuardService
{
    public static readonly TimeSpan CaptchaLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan StateLifetime = TimeSpan.FromHours(24);

    private readonly IMemoryCache _cache;
    private readonly ILogger<LoginGuardService> _logger;
    private readonly object _sync = new();

    public LoginGuardService(IMemoryCache cache, ILogger<LoginGuardService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public LoginProtectionStatus GetStatus(string? userId)
    {
        var key = Normalize(userId);
        if (key.Length == 0)
            return new LoginProtectionStatus();

        lock (_sync)
        {
            return BuildStatus(GetState(key));
        }
    }

    public LoginGuardCheckResult CheckAttempt(string? userId, string? captchaId, string? captchaAnswer)
    {
        var key = Normalize(userId);
        if (key.Length == 0)
            return new LoginGuardCheckResult { Status = LoginGuardCheckStatus.Allowed };

        lock (_sync)
        {
            var state = GetState(key);
            var now = DateTimeOffset.UtcNow;

            if (state.LockedUntil is DateTimeOffset until && until > now)
            {
                return new LoginGuardCheckResult
                {
                    Status = LoginGuardCheckStatus.Locked,
                    Protection = BuildStatus(state, now)
                };
            }

            if (state.FailedAttempts >= 1)
            {
                if (string.IsNullOrWhiteSpace(captchaId) || string.IsNullOrWhiteSpace(captchaAnswer))
                {
                    return new LoginGuardCheckResult
                    {
                        Status = LoginGuardCheckStatus.CaptchaRequired,
                        Protection = BuildStatus(state, now)
                    };
                }

                if (!VerifyCaptcha(captchaId, captchaAnswer))
                {
                    return new LoginGuardCheckResult
                    {
                        Status = LoginGuardCheckStatus.CaptchaInvalid,
                        Protection = BuildStatus(state, now)
                    };
                }
            }

            return new LoginGuardCheckResult { Status = LoginGuardCheckStatus.Allowed };
        }
    }

    public LoginProtectionStatus RecordFailure(string? userId)
    {
        var key = Normalize(userId);
        if (key.Length == 0)
            return new LoginProtectionStatus();

        lock (_sync)
        {
            var state = GetState(key);
            var now = DateTimeOffset.UtcNow;
            state.FailedAttempts++;

            state.LockedUntil = state.FailedAttempts switch
            {
                2 => now.AddSeconds(30),
                3 => now.AddMinutes(10),
                >= 4 => now.AddMinutes(60),
                _ => null
            };

            SaveState(key, state);

            _logger.LogInformation(
                "Login gagal untuk {UserId}: percobaan ke-{Attempts}, pinalti {PenaltySeconds} detik",
                key, state.FailedAttempts, GetRemainingSeconds(state, now));

            return BuildStatus(state, now);
        }
    }

    public void RecordSuccess(string? userId)
    {
        var key = Normalize(userId);
        if (key.Length == 0)
            return;

        lock (_sync)
        {
            _cache.Remove(StateCacheKey(key));
        }
    }

    private LoginProtectionStatus BuildStatus(AttemptState state, DateTimeOffset? nowOverride = null)
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var remainingSeconds = GetRemainingSeconds(state, now);
        var lockedUntil = remainingSeconds > 0 ? state.LockedUntil : null;
        var requiresCaptcha = state.FailedAttempts >= 1;

        return new LoginProtectionStatus
        {
            RequiresCaptcha = requiresCaptcha,
            Captcha = requiresCaptcha ? CreateCaptcha() : null,
            RetryAfterSeconds = remainingSeconds,
            LockedUntil = lockedUntil,
            FailedAttempts = state.FailedAttempts
        };
    }

    private static int GetRemainingSeconds(AttemptState state, DateTimeOffset now)
    {
        if (state.LockedUntil is DateTimeOffset until && until > now)
            return (int)Math.Ceiling((until - now).TotalSeconds);

        return 0;
    }

    private CaptchaChallenge CreateCaptcha()
    {
        var a = Random.Shared.Next(1, 10);
        var b = Random.Shared.Next(1, 10);
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

        _cache.Set(CaptchaCacheKey(id), a + b, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CaptchaLifetime
        });

        return new CaptchaChallenge
        {
            Id = id,
            Question = $"{a} + {b} = ?"
        };
    }

    private bool VerifyCaptcha(string captchaId, string captchaAnswer)
    {
        var cacheKey = CaptchaCacheKey(captchaId.Trim());
        var found = _cache.TryGetValue(cacheKey, out int expected);

        // Captcha sekali pakai: hapus setelah dicek.
        _cache.Remove(cacheKey);

        if (!found)
            return false;

        return int.TryParse(captchaAnswer.Trim(), out var answer) && answer == expected;
    }

    private AttemptState GetState(string key)
    {
        if (_cache.TryGetValue(StateCacheKey(key), out AttemptState? state) && state != null)
            return state;

        return new AttemptState();
    }

    private void SaveState(string key, AttemptState state)
    {
        _cache.Set(StateCacheKey(key), state, new MemoryCacheEntryOptions
        {
            SlidingExpiration = StateLifetime
        });
    }

    private static string Normalize(string? userId) => (userId ?? string.Empty).Trim().ToLowerInvariant();
    private static string StateCacheKey(string key) => $"login-guard:{key}";
    private static string CaptchaCacheKey(string id) => $"login-captcha:{id}";

    private sealed class AttemptState
    {
        public int FailedAttempts { get; set; }
        public DateTimeOffset? LockedUntil { get; set; }
    }
}
