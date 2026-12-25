using System.Security.Cryptography;
using System.Text;

namespace Backend.Middleware;

public sealed class AppKeyMiddleware
{
    public const string HeaderName = "X-App-Key";
    private static readonly PathString[] PublicPaths =
    [
        new("/swagger"),
        new("/favicon.ico")
    ];
    private readonly RequestDelegate _next;
    private readonly byte[] _configuredKey;

    public AppKeyMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        var key = configuration["AppSecurity:AppKey"];
        if (key is null || key.Length != 15 || key.Any(c => c is < '0' or > '9'))
            throw new InvalidOperationException("AppSecurity:AppKey must be configured as exactly 15 digits.");
        _configuredKey = Encoding.ASCII.GetBytes(key);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (HttpMethods.IsOptions(context.Request.Method) ||
            PublicPaths.Any(path => context.Request.Path.StartsWithSegments(path)))
        {
            await _next(context);
            return;
        }

        var suppliedBytes = Encoding.ASCII.GetBytes(context.Request.Headers[HeaderName].ToString());
        if (suppliedBytes.Length != _configuredKey.Length ||
            !CryptographicOperations.FixedTimeEquals(suppliedBytes, _configuredKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "App key tidak valid." });
            return;
        }

        await _next(context);
    }
}
