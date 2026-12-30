using Microsoft.Extensions.Configuration;

namespace jayasakti_android.Services;

public static class BackendUrl
{
    public static string Resolve(IConfiguration configuration)
    {
        // 1. Aspire-injected endpoint (dynamic port assigned by AppHost) takes precedence.
        var injected = Environment.GetEnvironmentVariable("Services__backend__http__0");
        if (!string.IsNullOrWhiteSpace(injected))
            return injected.Trim().TrimEnd('/');

        // 2. Explicit BACKEND_URL environment variable.
        var backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL");
        if (!string.IsNullOrWhiteSpace(backendUrl))
            return backendUrl.Trim().TrimEnd('/');

        // 3. Configured Api:BaseUrl from appsettings.json (fallback for standalone runs).
        var configured = configuration["Api:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.Trim().TrimEnd('/');

#if DEBUG
        return "http://localhost:5134";
#else
        return "https://jayasaktiapi.edigitalinformatika.my.id";
#endif
    }
}