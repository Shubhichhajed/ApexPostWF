using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ApexPost.Api.Controllers;
using ApexPost.Api.Models;
using ApexPost.Api.Security;
using ApexPost.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace ApexPost.UnitTests.Api;

/// <summary>Staff sign-in for the admin panel: role mapping, token contents and HTTP mapping.</summary>
public sealed class StaffLoginAndTokenTests
{
    private const string SigningKey = "unit-test-signing-key-not-a-secret-0123456789";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(StaffRole.Administrator, ApiRoles.Admin)]
    [InlineData(StaffRole.BranchManager, ApiRoles.Manager)]
    [InlineData(StaffRole.CounterClerk, null)]
    [InlineData(StaffRole.Auditor, null)]
    public void ToApiRole_MapsOnlyAdministratorsAndBranchManagers(StaffRole staffRole, string? expected)
    {
        Assert.Equal(expected, StaffRoleMapping.ToApiRole(staffRole));
    }

    [Fact]
    public void Issue_StaffToken_IsValidForTheApiAndCarriesRoleSubjectAndExpiry()
    {
        // Arrange
        var issuer = new JwtTokenIssuer(Configuration(accessTokenMinutes: 30), new FixedTimeProvider(Now));

        // Act
        var issued = issuer.Issue("staff-123", "Demo Staff 04", ApiRoles.Admin, [new Claim("branch", "IND01")], issuer.DefaultLifetime);

        // Assert
        Assert.Equal(Now.AddMinutes(30), issued.ExpiresAtUtc);
        Assert.Equal(1800, issued.ExpiresInSeconds);
        var principal = new JwtSecurityTokenHandler().ValidateToken(issued.AccessToken, new TokenValidationParameters
        {
            ValidIssuer = "https://apexpost.local",
            ValidAudience = "apexpost-api",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            ValidateLifetime = false
        }, out _);
        Assert.True(principal.IsInRole(ApiRoles.Admin));
        Assert.Equal("IND01", principal.FindFirst("branch")?.Value);
    }

    [Fact]
    public void Issue_TokenSignedWithAnotherKey_FailsValidation()
    {
        // Arrange: a tampered/forged token must not validate against the real key.
        var issuer = new JwtTokenIssuer(Configuration(30, "attacker-controlled-key-0123456789-abcdefgh"), new FixedTimeProvider(Now));
        var forged = issuer.Issue("staff-123", "x", ApiRoles.Admin, null, TimeSpan.FromMinutes(5));

        // Act / Assert
        Assert.ThrowsAny<SecurityTokenException>(() => new JwtSecurityTokenHandler().ValidateToken(forged.AccessToken,
            new TokenValidationParameters
            {
                ValidIssuer = "https://apexpost.local",
                ValidAudience = "apexpost-api",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                ValidateLifetime = false
            }, out _));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(30, 30)]
    [InlineData(10_000, 480)]
    public void DefaultLifetime_IsClampedBetweenOneMinuteAndEightHours(int configured, int expectedMinutes)
    {
        var issuer = new JwtTokenIssuer(Configuration(configured), new FixedTimeProvider(Now));
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), issuer.DefaultLifetime);
    }

    [Theory]
    [InlineData(LoginOutcome.InvalidCredentials, StatusCodes.Status401Unauthorized)]
    [InlineData(LoginOutcome.NotPermitted, StatusCodes.Status403Forbidden)]
    public async Task Login_Failure_ReturnsProblemWithMatchingStatus(LoginOutcome outcome, int expectedStatus)
    {
        // Arrange
        var service = new Mock<IStaffLoginService>();
        service.Setup(x => x.LoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoginResult(outcome));

        // Act
        var result = await Controller(service.Object).Login(new LoginRequest { Email = "a@apexpost.local", Password = "x" }, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(expectedStatus, problem.StatusCode);
        Assert.DoesNotContain("a@apexpost.local", ((ProblemDetails)problem.Value!).Detail ?? string.Empty);
    }

    [Fact]
    public async Task Login_Success_Returns200WithBearerTokenAndRole()
    {
        // Arrange
        var service = new Mock<IStaffLoginService>();
        service.Setup(x => x.LoginAsync("admin@apexpost.local", "pw", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoginResult(LoginOutcome.Success, new IssuedToken("header.payload.signature", Now.AddMinutes(30), 1800),
                ApiRoles.Admin, "Demo Staff 04"));

        // Act
        var result = await Controller(service.Object).Login(new LoginRequest { Email = "admin@apexpost.local", Password = "pw" }, CancellationToken.None);

        // Assert
        var body = Assert.IsType<LoginResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("Bearer", body.TokenType);
        Assert.Equal(ApiRoles.Admin, body.Role);
        Assert.Equal(1800, body.ExpiresIn);
    }

    private static AuthController Controller(IStaffLoginService service) => new(service)
    {
        ControllerContext = new ControllerContext(new ActionContext(new DefaultHttpContext(),
            new RouteData(new RouteValueDictionary { ["version"] = "2" }), new ControllerActionDescriptor())),
        ProblemDetailsFactory = new SimpleProblemDetailsFactory()
    };

    private static IConfiguration Configuration(int accessTokenMinutes, string signingKey = SigningKey) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Issuer"] = "https://apexpost.local",
            ["Auth:Audience"] = "apexpost-api",
            ["Auth:SigningKey"] = signingKey,
            ["Auth:AccessTokenMinutes"] = accessTokenMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture)
        }).Build();

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class SimpleProblemDetailsFactory : ProblemDetailsFactory
    {
        public override ProblemDetails CreateProblemDetails(HttpContext httpContext, int? statusCode = null, string? title = null,
            string? type = null, string? detail = null, string? instance = null)
            => new() { Status = statusCode ?? 500, Title = title, Type = type, Detail = detail, Instance = instance };

        public override ValidationProblemDetails CreateValidationProblemDetails(HttpContext httpContext, ModelStateDictionary modelStateDictionary,
            int? statusCode = null, string? title = null, string? type = null, string? detail = null, string? instance = null)
            => new(modelStateDictionary) { Status = statusCode ?? 400, Title = title, Type = type, Detail = detail, Instance = instance };
    }
}
