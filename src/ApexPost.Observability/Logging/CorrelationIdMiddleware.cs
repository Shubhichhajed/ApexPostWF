using System.Diagnostics;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace ApexPost.Observability.Logging;

/// <summary>
/// Gives every request a correlation ID and puts it in the log context and the X-Correlation-Id response header.
/// An incoming X-Correlation-Id is reused only when it is a short, safe token (no CR/LF, so no log injection);
/// otherwise the W3C trace ID is used, which makes the correlation ID and the trace ID the same value.
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string PropertyName = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var correlationId = Resolve(context);
        context.Items[PropertyName] = correlationId;
        Activity.Current?.SetTag("apexpost.correlation_id", correlationId);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(PropertyName, correlationId))
        {
            await next(context);
        }
    }

    /// <summary>Uses a safe incoming header value, else the trace ID, else the ASP.NET Core request ID.</summary>
    public static string Resolve(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var incoming = context.Request.Headers[HeaderName].ToString();
        if (!string.IsNullOrEmpty(incoming) && SafeCorrelationId().IsMatch(incoming))
        {
            return incoming;
        }

        return Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 50)]
    private static partial Regex SafeCorrelationId();
}

/// <summary>
/// Runs after authentication and adds the caller's opaque identifiers (never a name, email or phone number)
/// to the log context: UserId (the "sub" claim) and, for couriers, CourierId.
/// </summary>
public sealed class UserLogContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (userId, courierId) = ReadIdentifiers(context.User);
        using (LogContext.PushProperty("UserId", userId))
        using (LogContext.PushProperty("CourierId", courierId))
        {
            await next(context);
        }
    }

    /// <summary>Opaque identifiers for the log context; "anonymous" when the request is not authenticated.</summary>
    public static (string UserId, string? CourierId) ReadIdentifiers(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return ("anonymous", null);
        }

        var userId = user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "authenticated";
        return (userId, user.FindFirst("courierId")?.Value);
    }
}
