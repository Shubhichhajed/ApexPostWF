using Asp.Versioning;
using ApexPost.Api.Models;
using ApexPost.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApexPost.Api.Controllers;

/// <summary>Staff sign-in for the Week 6 admin panel. Rate limited per client address.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v{version:apiVersion}/auth")]
[ApiVersion("2.0")]
[Produces("application/json")]
public sealed class AuthController(IStaffLoginService loginService) : ControllerBase
{
    /// <summary>Signs a staff member in and returns a short-lived JWT (Administrator: Admin role, Branch manager: Manager role).</summary>
    [HttpPost("login", Name = "Login")]
    [Consumes("application/json")]
    [EnableRateLimiting(LoginRateLimit.PolicyName)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [EndpointSummary("Sign in a staff member")]
    [Tags("Auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await loginService.LoginAsync(request.Email, request.Password, cancellationToken);
        return result.Outcome switch
        {
            LoginOutcome.Success when result.Token is not null => Ok(new LoginResponse
            {
                AccessToken = result.Token.AccessToken,
                ExpiresIn = result.Token.ExpiresInSeconds,
                ExpiresAtUtc = result.Token.ExpiresAtUtc.UtcDateTime,
                Role = result.Role ?? string.Empty,
                DisplayName = result.DisplayName ?? string.Empty
            }),
            LoginOutcome.NotPermitted => Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not permitted",
                detail: "This account is not allowed to use the admin panel."),
            _ => Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid credentials",
                detail: "The email address or password is incorrect.")
        };
    }
}

/// <summary>Fixed-window limit for sign-in attempts: 5 per minute per client address.</summary>
public static class LoginRateLimit
{
    public const string PolicyName = "login";
    /// <summary>Optional override (integration tests raise it so the suite is not throttled).</summary>
    public const string ConfigurationKey = "Auth:LoginAttemptsPerMinute";
    public const int PermitLimit = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
}
