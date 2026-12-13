namespace ApexPost.Api.Security;

/// <summary>
/// Week 6 (SECURITY-FINDINGS.md, B-06): the API sent no browser security headers. JSON responses now carry
/// nosniff, a deny-all CSP, DENY framing and no-referrer; API responses are never cached because they hold
/// personal data. Swagger UI (Development only) is left without the CSP because it needs its own scripts.
/// HSTS is added by UseHsts outside Development.
/// </summary>
public sealed class ApiSecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.OnStarting(() =>
        {
            Apply(context);
            return Task.CompletedTask;
        });
        return next(context);
    }

    /// <summary>Writes the headers. Public so a unit test can check them without a server.</summary>
    public static void Apply(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        if (!context.Request.Path.StartsWithSegments("/swagger"))
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/dev"))
            headers.CacheControl = "no-store";
    }
}
