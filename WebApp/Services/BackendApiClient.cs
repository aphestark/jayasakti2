using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace WebApp.Services;

/// <summary>
/// HttpClient khusus API Backend (base address dari <see cref="BackendUrl"/>).
/// Dipisah dari HttpClient default agar base address tidak saling menimpa.
/// </summary>
public class BackendApiClient
{
    public HttpClient Http { get; }

    public BackendApiClient(IConfiguration configuration)
    {
        var appKey = configuration["AppSecurity:AppKey"];
        if (appKey is null || appKey.Length != 15 || appKey.Any(c => c is < '0' or > '9'))
            throw new InvalidOperationException("AppSecurity:AppKey must be configured as exactly 15 digits.");

        Http = new HttpClient(new CookieCredentialsHandler())
        {
            BaseAddress = new Uri(BackendUrl.Resolve(configuration)),
            Timeout = TimeSpan.FromSeconds(15)
        };
        Http.DefaultRequestHeaders.Add("X-App-Key", appKey);
    }
}

internal sealed class CookieCredentialsHandler : DelegatingHandler
{
    public CookieCredentialsHandler() : base(new HttpClientHandler()) { }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        return base.SendAsync(request, cancellationToken);
    }
}
