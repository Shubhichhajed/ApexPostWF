using System.Globalization;
using System.Security.Claims;
using ApexPost.Client.Generated;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ApexPost.Admin.Security;

/// <summary>
/// The admin session is a cookie principal built from the API's login response. The API token and its expiry
/// travel inside the encrypted cookie as claims; in Blazor Server they stay in server memory and are never
/// rendered to the page or exposed to JavaScript.
/// </summary>
public static class SessionClaims
{
    public const string AccessTokenClaim = "apexpost:access_token";
    public const string ExpiresAtClaim = "apexpost:expires_at";
    public const string AdminRole = "Admin";
    public const string ManagerRole = "Manager";

    /// <summary>Tokens this close to expiry are treated as expired, so a request never leaves with a dying token.</summary>
    public static readonly TimeSpan ExpirySkew = TimeSpan.FromSeconds(30);

    public static ClaimsPrincipal CreatePrincipal(LoginResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (string.IsNullOrWhiteSpace(response.AccessToken))
            throw new InvalidOperationException("The API returned no access token.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(response.DisplayName) ? "Staff member" : response.DisplayName),
            new(ClaimTypes.Role, response.Role ?? string.Empty),
            new(AccessTokenClaim, response.AccessToken),
            new(ExpiresAtClaim, response.ExpiresAtUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static string? GetAccessToken(ClaimsPrincipal? user) => user?.FindFirst(AccessTokenClaim)?.Value;

    public static DateTimeOffset? GetExpiry(ClaimsPrincipal? user) =>
        long.TryParse(user?.FindFirst(ExpiresAtClaim)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    /// <summary>True when there is no expiry, or it is within <see cref="ExpirySkew"/> of now.</summary>
    public static bool IsExpired(ClaimsPrincipal? user, DateTimeOffset nowUtc) =>
        GetExpiry(user) is not { } expiresAt || expiresAt <= nowUtc.Add(ExpirySkew);

    /// <summary>Managers can browse; the API answers 403 to their changes. The UI says so up front.</summary>
    public static bool IsReadOnly(ClaimsPrincipal? user) => user?.IsInRole(AdminRole) != true;
}
