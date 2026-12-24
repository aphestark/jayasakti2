using JayaSakti.Contracts;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;

namespace Backend.Services;

/// <summary>
/// Menyimpan sesi login operator di memori (IMemoryCache) dan menerbitkan
/// token opaque untuk WebApp.
///
/// Catatan desain:
/// - Token acak 256-bit, tidak pernah diturunkan dari kredensial user.
/// - Sesi hilang saat proses backend restart (cukup untuk skala aplikasi ini,
///   karena WebApp akan diarahkan ke halaman login lagi).
/// - Token bukan JWT, jadi tidak ada secret signing key yang perlu dikelola.
/// </summary>
public interface IAuthSessionStore
{
    /// <summary>Menerbitkan sesi baru untuk operator yang sudah terautentikasi.</summary>
    (string Token, DateTimeOffset ExpiresAt) CreateSession(OperatorInfo operatorInfo);

    /// <summary>Mengambil data sesi dari token. Null bila token tidak dikenal/kedaluwarsa.</summary>
    OperatorInfo? GetSession(string? token);

    /// <summary>Menghapus sesi (logout).</summary>
    void RemoveSession(string? token);
}

public class AuthSessionStore : IAuthSessionStore
{
    /// <summary>Masa berlaku sesi. Setelah ini user harus login ulang.</summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);

    private readonly IMemoryCache _cache;
    private readonly ILogger<AuthSessionStore> _logger;

    public AuthSessionStore(IMemoryCache cache, ILogger<AuthSessionStore> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public (string Token, DateTimeOffset ExpiresAt) CreateSession(OperatorInfo operatorInfo)
    {
        // 32 byte acak -> 64 karakter hex. Opaque, tidak membocorkan data user.
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var expiresAt = DateTimeOffset.UtcNow.Add(SessionLifetime);

        _cache.Set(CacheKey(token), operatorInfo, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = expiresAt
        });

        _logger.LogInformation("Sesi dibuat untuk operator {UserId}, kedaluwarsa {ExpiresAt}", operatorInfo.UserId, expiresAt);
        return (token, expiresAt);
    }

    public OperatorInfo? GetSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        return _cache.TryGetValue(CacheKey(token), out OperatorInfo? info) ? info : null;
    }

    public void RemoveSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        _cache.Remove(CacheKey(token));
    }

    private static string CacheKey(string token) => $"operator-session:{token}";
}
