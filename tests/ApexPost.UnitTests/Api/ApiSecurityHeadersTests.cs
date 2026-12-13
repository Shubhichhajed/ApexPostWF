using ApexPost.Api.Security;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace ApexPost.UnitTests.Api;

/// <summary>Regression tests for SECURITY-FINDINGS.md B-06 (missing security headers on API responses).</summary>
public sealed class ApiSecurityHeadersTests
{
    [Fact]
    public void Apply_ApiPath_AddsNosniffCspFramingAndNoStore()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v2/shipments";

        // Act
        ApiSecurityHeadersMiddleware.Apply(context);

        // Assert
        var headers = context.Response.Headers;
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("DENY", headers.XFrameOptions.ToString());
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", headers.ContentSecurityPolicy.ToString());
        Assert.Equal("no-store", headers.CacheControl.ToString());
        Assert.Equal("no-referrer", headers["Referrer-Policy"].ToString());
    }

    [Fact]
    public void Apply_SwaggerPath_KeepsNosniffButSkipsCsp()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Path = "/swagger/index.html";

        // Act
        ApiSecurityHeadersMiddleware.Apply(context);

        // Assert
        Assert.Equal("nosniff", context.Response.Headers.XContentTypeOptions.ToString());
        Assert.False(context.Response.Headers.ContainsKey("Content-Security-Policy"));
    }
}
