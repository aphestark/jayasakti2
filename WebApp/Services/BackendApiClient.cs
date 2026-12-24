namespace WebApp.Services;

/// <summary>
/// HttpClient khusus API Backend (base address dari <see cref="BackendUrl"/>).
/// Dipisah dari HttpClient default agar base address tidak saling menimpa.
/// </summary>
public class BackendApiClient
{
    public HttpClient Http { get; }

    public BackendApiClient()
    {
        Http = new HttpClient
        {
            BaseAddress = new Uri(BackendUrl.Resolve()),
            Timeout = TimeSpan.FromSeconds(15)
        };
    }
}
