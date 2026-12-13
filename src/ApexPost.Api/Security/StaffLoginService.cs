using System.Security.Claims;
using ApexPost.Api.Telemetry;
using ApexPost.Application;
using ApexPost.Domain;
using ApexPost.Infrastructure;
using ApexPost.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Api.Security;

/// <summary>Result of a staff sign-in.</summary>
public enum LoginOutcome
{
    Success,
    InvalidCredentials,
    NotPermitted
}

/// <summary>Outcome plus, on success, the issued token and the API role it carries.</summary>
public sealed record LoginResult(LoginOutcome Outcome, IssuedToken? Token = null, string? Role = null, string? DisplayName = null);

/// <summary>Signs staff in against the Week 3 Staff table (PBKDF2 hashes) and issues an API token.</summary>
public interface IStaffLoginService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
}

/// <summary>Which Week 3 staff roles may use the admin panel, and the API role they receive.</summary>
public static class StaffRoleMapping
{
    public static string? ToApiRole(StaffRole role) => role switch
    {
        StaffRole.Administrator => ApiRoles.Admin,
        StaffRole.BranchManager => ApiRoles.Manager,
        _ => null
    };
}

/// <summary>
/// Security notes: unknown emails are verified against a dummy PBKDF2 hash so the response time does not reveal
/// which emails exist; unknown email, wrong password and inactive account all give the same 401; the email and
/// password are never logged (only the opaque staff ID once the account is identified).
/// </summary>
public sealed class StaffLoginService(ApexPostDbContext dbContext, IPasswordService passwords, JwtTokenIssuer tokens,
    ILogger<StaffLoginService> logger) : IStaffLoginService
{
    private const string UnconfiguredHash = "UNCONFIGURED";
    private static readonly Lazy<string> DummyHash = new(() => new Pbkdf2PasswordService().Hash(Guid.NewGuid().ToString("N")));

    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = (email ?? string.Empty).Trim();
        var staff = await dbContext.Staff.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);

        var hasRealHash = staff is not null && !string.IsNullOrWhiteSpace(staff.PasswordHash) && staff.PasswordHash != UnconfiguredHash;
        var passwordMatches = passwords.Verify(hasRealHash ? staff!.PasswordHash : DummyHash.Value, password ?? string.Empty);
        if (staff is null || !hasRealHash || !passwordMatches || staff.Status != StaffStatus.Active)
        {
            logger.LogWarning("Staff sign-in rejected: invalid credentials");
            ApiTelemetry.RecordLogin("invalid_credentials");
            return new LoginResult(LoginOutcome.InvalidCredentials);
        }

        var role = StaffRoleMapping.ToApiRole(staff.Role);
        if (role is null)
        {
            logger.LogWarning("Staff {StaffId} with role {StaffRole} is not permitted to use the admin panel", staff.Id, staff.Role);
            ApiTelemetry.RecordLogin("not_permitted");
            return new LoginResult(LoginOutcome.NotPermitted);
        }

        var token = tokens.Issue(staff.Id, staff.Name, role, [new Claim("branch", staff.HomeBranchCode)], tokens.DefaultLifetime);
        logger.LogInformation("Staff {StaffId} signed in with API role {Role}", staff.Id, role);
        ApiTelemetry.RecordLogin("success");
        return new LoginResult(LoginOutcome.Success, token, role, staff.Name);
    }
}
