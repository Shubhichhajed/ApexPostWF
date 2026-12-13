using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ApexPost.Api.Security;

/// <summary>A signed access token and when it stops being valid.</summary>
public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAtUtc, int ExpiresInSeconds);

/// <summary>
/// Issues the API's HS256 JWTs. Used by the staff login endpoint (admin panel) and by the Development-only
/// /dev/token endpoint, so both produce exactly the claims that the JWT bearer handler validates.
/// </summary>
public sealed class JwtTokenIssuer(IConfiguration configuration, TimeProvider time)
{
    public const string AccessTokenMinutesKey = "Auth:AccessTokenMinutes";
    private const int DefaultAccessTokenMinutes = 30;

    /// <summary>Lifetime for staff tokens: Auth:AccessTokenMinutes, default 30, clamped to 1-480 minutes.</summary>
    public TimeSpan DefaultLifetime =>
        TimeSpan.FromMinutes(Math.Clamp(configuration.GetValue(AccessTokenMinutesKey, DefaultAccessTokenMinutes), 1, 480));

    public IssuedToken Issue(string subject, string displayName, string role, IEnumerable<Claim>? extraClaims, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        var signingKey = configuration["Auth:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
            throw new InvalidOperationException("Auth:SigningKey must be configured with at least 32 bytes.");

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(displayName) ? subject : displayName),
            new(ClaimTypes.Role, role)
        };
        if (extraClaims is not null)
            claims.AddRange(extraClaims);

        var now = time.GetUtcNow();
        var expires = now.Add(lifetime);
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(configuration["Auth:Issuer"], configuration["Auth:Audience"], claims,
            notBefore: now.UtcDateTime, expires: expires.UtcDateTime, signingCredentials: credentials);
        return new IssuedToken(new JwtSecurityTokenHandler().WriteToken(jwt), expires, (int)lifetime.TotalSeconds);
    }
}
