using System.Security.Claims;
using ApexPost.Admin.Security;
using ApexPost.Admin.Services;
using ApexPost.Client.Generated;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace ApexPost.Admin.Tests;

/// <summary>Login, token expiry, read-only role and safe redirects (B1).</summary>
public sealed class SessionAndRedirectTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreatePrincipal_CarriesNameRoleTokenAndExpiry()
    {
        var principal = SessionClaims.CreatePrincipal(Response("Admin", Now.AddMinutes(30)));

        Assert.True(principal.Identity?.IsAuthenticated);
        Assert.Equal("Demo Staff 04", principal.Identity?.Name);
        Assert.True(principal.IsInRole("Admin"));
        Assert.Equal("header.payload.signature", SessionClaims.GetAccessToken(principal));
        Assert.Equal(Now.AddMinutes(30), SessionClaims.GetExpiry(principal));
    }

    [Theory]
    [InlineData(30, false)]  // plenty of time left
    [InlineData(1, false)]   // a minute left
    [InlineData(0, true)]    // expiring now
    [InlineData(-5, true)]   // already expired
    public void IsExpired_UsesTheTokenExpiryWithThirtySecondsSkew(int minutesLeft, bool expected)
    {
        var principal = SessionClaims.CreatePrincipal(Response("Admin", Now.AddMinutes(minutesLeft)));

        Assert.Equal(expected, SessionClaims.IsExpired(principal, Now));
    }

    [Fact]
    public void IsExpired_NoExpiryClaim_IsTreatedAsExpired()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "x")], "Cookies"));

        Assert.True(SessionClaims.IsExpired(principal, Now));
    }

    [Theory]
    [InlineData("Admin", false)]
    [InlineData("Manager", true)]
    public void IsReadOnly_OnlyAdminsCanChangeData(string role, bool expected)
    {
        var principal = SessionClaims.CreatePrincipal(Response(role, Now.AddMinutes(30)));

        Assert.Equal(expected, SessionClaims.IsReadOnly(principal));
    }

    [Fact]
    public void CreatePrincipal_MissingToken_Throws()
    {
        var response = Response("Admin", Now.AddMinutes(30));
        response.AccessToken = "";

        Assert.Throws<InvalidOperationException>(() => SessionClaims.CreatePrincipal(response));
    }

    [Theory]
    [InlineData("/shipments", "/shipments")]
    [InlineData("/shipments/APX-12345678/edit", "/shipments/APX-12345678/edit")]
    [InlineData("//evil.example/phish", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("javascript:alert(1)", "/")]
    [InlineData("/login?ReturnUrl=%2F", "/")]
    [InlineData(null, "/")]
    public void SafeReturnUrl_OnlyAllowsLocalPaths(string? returnUrl, string expected) =>
        Assert.Equal(expected, LoginRedirect.SafeReturnUrl(returnUrl));

    [Theory]
    [InlineData(400, "Enter a valid email address and a password.")]
    [InlineData(401, "The email address or password is incorrect.")]
    [InlineData(403, "This account is not allowed to use the admin panel.")]
    [InlineData(429, "Too many sign-in attempts. Wait a minute and try again.")]
    public void DescribeFailure_GivesAClearMessagePerStatus(int status, string expected)
    {
        var error = new ApiError(status, "t", null, ApiError.NoFieldErrors, null);

        Assert.Equal(expected, AdminSignInService.DescribeFailure(error));
    }

    [Fact]
    public void AppendQuery_AddsReasonWithTheRightSeparator()
    {
        Assert.Equal("/login?ReturnUrl=%2F&reason=expired", AdminCookieEvents.AppendQuery("/login?ReturnUrl=%2F", "reason", "expired"));
        Assert.Equal("/login?reason=expired", AdminCookieEvents.AppendQuery("/login", "reason", "expired"));
    }

    [Fact]
    public void SecurityHeaders_IncludeCspNosniffAndFrameDeny()
    {
        IHeaderDictionary headers = new HeaderDictionary();

        AdminSecurityHeadersMiddleware.Apply(headers);

        Assert.Contains("frame-ancestors 'none'", headers.ContentSecurityPolicy.ToString());
        Assert.Contains("script-src 'self'", headers.ContentSecurityPolicy.ToString());
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("DENY", headers.XFrameOptions.ToString());
    }

    private static LoginResponse Response(string role, DateTimeOffset expiresAt) => new()
    {
        AccessToken = "header.payload.signature",
        TokenType = "Bearer",
        ExpiresIn = 1800,
        ExpiresAtUtc = expiresAt,
        Role = role,
        DisplayName = "Demo Staff 04"
    };
}
