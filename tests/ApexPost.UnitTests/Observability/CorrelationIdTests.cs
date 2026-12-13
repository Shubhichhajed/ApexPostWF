using System.Security.Claims;
using ApexPost.Observability;
using ApexPost.Observability.Logging;
using Microsoft.AspNetCore.Http;
using Serilog.Events;
using Xunit;

namespace ApexPost.UnitTests.Observability;

public sealed class CorrelationIdTests
{
    [Fact]
    public void Resolve_SafeIncomingHeader_IsReused()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "admin-7f3a.42";

        Assert.Equal("admin-7f3a.42", CorrelationIdMiddleware.Resolve(context));
    }

    [Theory]
    [InlineData("abc\r\nFAKE LOG LINE")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("this-value-is-much-too-long-to-be-a-correlation-id-0123456789-0123456789")]
    public void Resolve_UnsafeIncomingHeader_IsIgnored(string incoming)
    {
        var context = new DefaultHttpContext { TraceIdentifier = "0HN-REQUEST" };
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = incoming;

        Assert.NotEqual(incoming, CorrelationIdMiddleware.Resolve(context));
    }

    [Fact]
    public void ReadIdentifiers_UsesOpaqueIdsNeverTheName()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "staff-42"), new Claim(ClaimTypes.Name, "Demo Staff 04"), new Claim("courierId", "courier-a")], "Bearer"));

        var (userId, courierId) = UserLogContextMiddleware.ReadIdentifiers(user);

        Assert.Equal("staff-42", userId);
        Assert.Equal("courier-a", courierId);
    }

    [Theory]
    [InlineData("/api/v2/shipments", 200, LogEventLevel.Information)]
    [InlineData("/api/v2/shipments", 404, LogEventLevel.Warning)]
    [InlineData("/api/v2/shipments", 500, LogEventLevel.Error)]
    [InlineData("/health", 200, LogEventLevel.Verbose)]
    public void GetRequestLogLevel_ByPathAndStatus(string path, int status, LogEventLevel expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Response.StatusCode = status;

        Assert.Equal(expected, ObservabilityExtensions.GetRequestLogLevel(context, 12.3, exception: null));
    }
}
