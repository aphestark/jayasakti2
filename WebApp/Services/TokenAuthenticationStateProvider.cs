using JayaSakti.Contracts;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace WebApp.Services;

/// <summary>
/// Menyediakan status autentikasi untuk AuthorizeRouteView / [Authorize].
///
/// Sesi dipulihkan sekali saat aplikasi start (localStorage + validasi ke
/// endpoint /auth/me). Setelah login/logout, NotifyAuthenticationStateChanged
/// dipanggil agar Router langsung mengevaluasi ulang hak akses halaman.
/// </summary>
public class TokenAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly AuthService _authService;
    private OperatorInfo? _current;
    private bool _initialized;
    private AuthenticationState _anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    public TokenAuthenticationStateProvider(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Data operator yang sedang login, null bila belum login.</summary>
    public OperatorInfo? CurrentUser => _current;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_initialized)
        {
            _current = await _authService.RestoreSessionAsync();
            _initialized = true;
        }

        return BuildState();
    }

    /// <summary>Dipanggil halaman login setelah Backend menerbitkan token.</summary>
    public async Task MarkUserAsAuthenticatedAsync(OperatorInfo session)
    {
        _current = session;
        _initialized = true;
        NotifyAuthenticationStateChanged(Task.FromResult(BuildState()));
        await Task.CompletedTask;
    }

    /// <summary>Dipanggil saat logout; membersihkan sesi di server dan browser.</summary>
    public async Task MarkUserAsLoggedOutAsync()
    {
        await _authService.LogoutAsync();
        _current = null;
        _initialized = true;
        NotifyAuthenticationStateChanged(Task.FromResult(BuildState()));
    }

    private AuthenticationState BuildState()
    {
        if (_current == null)
            return _anonymous;

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, _current.UserId),
            new("userId", _current.UserId)
        };

        if (_current.Hak.HasValue)
            claims.Add(new Claim("hak", _current.Hak.Value.ToString()));

        if (_current.AreaTran.HasValue)
            claims.Add(new Claim("areaTran", _current.AreaTran.Value.ToString()));

        var identity = new ClaimsIdentity(claims, authenticationType: "OperatorSession");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }
}
