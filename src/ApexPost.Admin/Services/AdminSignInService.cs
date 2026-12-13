using ApexPost.Admin.Security;
using ApexPost.Client.Generated;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ApexPost.Admin.Services;

/// <summary>Result of a sign-in attempt.</summary>
public sealed record SignInOutcome(bool Succeeded, ApiError? Error)
{
    public static readonly SignInOutcome Success = new(true, null);
}

/// <summary>
/// Calls POST /api/v2/auth/login through the generated client and, on success, issues the admin cookie that
/// carries the JWT. The cookie lifetime is set to the token's own expiry, and is never extended.
/// </summary>
public sealed class AdminSignInService(ApexApiSession session, ILogger<AdminSignInService> logger)
{
    public async Task<SignInOutcome> SignInAsync(HttpContext httpContext, string email, string password,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        LoginResponse response;
        try
        {
            response = await session.CreateAnonymousClient()
                .LoginAsync(new LoginRequest { Email = email.Trim(), Password = password }, cancellationToken);
        }
        catch (Exception ex) when (ApiErrorMapper.IsApiFailure(ex))
        {
            var error = ApiErrorMapper.From(ex);
            // Never the email or password: only the outcome.
            logger.LogWarning("Admin sign-in failed with status {StatusCode}", error.Status);
            return new SignInOutcome(false, error);
        }

        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, SessionClaims.CreatePrincipal(response),
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = false,
                ExpiresUtc = response.ExpiresAtUtc
            });
        logger.LogInformation("Admin sign-in succeeded with role {Role}", response.Role);
        return SignInOutcome.Success;
    }

    /// <summary>The message shown on the login page for a failed attempt.</summary>
    public static string DescribeFailure(ApiError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Status switch
        {
            400 => "Enter a valid email address and a password.",
            401 => "The email address or password is incorrect.",
            403 => "This account is not allowed to use the admin panel.",
            429 => "Too many sign-in attempts. Wait a minute and try again.",
            503 or 504 => error.Detail ?? error.Title,
            _ => $"{error.Title}. Please try again."
        };
    }
}
