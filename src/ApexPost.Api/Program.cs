using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Asp.Versioning;
using ApexPost.Api.Controllers;
using ApexPost.Api.Data;
using ApexPost.Api.Diagnostics;
using ApexPost.Api.Middleware;
using ApexPost.Api.Security;
using ApexPost.Api.Services;
using ApexPost.Api.Telemetry;
using ApexPost.Application;
using ApexPost.Infrastructure;
using ApexPost.Infrastructure.Data;
using ApexPost.Observability;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// Composition root and pipeline configuration only. Business rules live in IShipmentService.
var builder = WebApplication.CreateBuilder(args);

// ---- Week 6: Serilog (levels/sinks from the "Serilog" section) + OpenTelemetry / Application Insights ----
builder.AddApexPostObservability("ApexPost.Api", [ApiTelemetry.SourceName], [ApiTelemetry.MeterName]);
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.Services.AddControllers();
builder.Services.Configure<RouteOptions>(options =>
    options.ConstraintMap["trackingNumber"] = typeof(TrackingNumberRouteConstraint));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks();

// ---- Versioning: /api/v{version}/..., v1 deprecated with a published sunset date ----
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(2, 0);
    options.AssumeDefaultVersionWhenUnspecified = false;
    options.ReportApiVersions = true; // api-supported-versions / api-deprecated-versions headers
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
    options.Policies.Sunset(1.0)
        .Effective(new DateTimeOffset(2027, 6, 30, 0, 0, 0, TimeSpan.Zero))
        .Link("https://developer.apexpost.example/api/versioning")
            .Title("ApexPost API versioning and sunset policy")
            .Type("text/html");
}).AddMvc().AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

// ---- OpenAPI: the built-in generator is the only generator (Swagger UI only renders its output) ----
foreach (var documentName in new[] { "v1", "v2" })
{
    builder.Services.AddOpenApi(documentName, options =>
    {
        // OpenAPI 3.0 keeps the document compatible with NSwag, which generates the client SDK.
        options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
        options.ShouldInclude = description => description.GroupName == documentName;
        options.AddDocumentTransformer<ApexPostOpenApiTransformer>();
        options.AddOperationTransformer<DeprecatedOperationTransformer>();
    });
}

// ---- JWT bearer authentication: issuer, audience, lifetime and signing key all validated ----
var issuer = builder.Configuration["Auth:Issuer"];
var audience = builder.Configuration["Auth:Audience"];
var signingKey = builder.Configuration["Auth:SigningKey"];
if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
    string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
{
    throw new InvalidOperationException(
        "Configure Auth:Issuer, Auth:Audience and a signing key of at least 32 bytes (Auth:SigningKey) with dotnet user-secrets.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            // 401 for missing, malformed or expired tokens, as ProblemDetails.
            OnChallenge = async context =>
            {
                context.HandleResponse();
                var expired = context.AuthenticateFailure is SecurityTokenExpiredException;
                context.Response.Headers.WWWAuthenticate = expired
                    ? "Bearer error=\"invalid_token\", error_description=\"The token has expired\""
                    : "Bearer";
                await Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized",
                    detail: expired ? "The access token has expired." : "A valid bearer token is required.")
                    .ExecuteAsync(context.HttpContext);
            },
            // 403 when the token is valid but the role is wrong.
            OnForbidden = context => Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Forbidden",
                    detail: "Your role is not permitted to perform this operation.")
                .ExecuteAsync(context.HttpContext)
        };
    });

// ---- Week 6: sign-in rate limit (per client address) ----
var loginAttemptsPerWindow = builder.Configuration.GetValue(LoginRateLimit.ConfigurationKey, LoginRateLimit.PermitLimit);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = ((int)LoginRateLimit.Window.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many sign-in attempts",
            detail: "Wait a minute before trying again.").ExecuteAsync(context.HttpContext);
    };
    options.AddPolicy(LoginRateLimit.PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = loginAttemptsPerWindow, Window = LoginRateLimit.Window, QueueLimit = 0, AutoReplenishment = true
        }));
});

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ApiRoles.Courier, policy => policy.RequireAuthenticatedUser().RequireRole(ApiRoles.Courier))
    .AddPolicy(ApiRoles.Admin, policy => policy.RequireAuthenticatedUser().RequireRole(ApiRoles.Admin));

// ---- Week 3 data layer reused unchanged; the API adds its own metadata/scan tables ----
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection with dotnet user-secrets.");
builder.Services.AddDbContext<ApexPostDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddDbContext<ApexPostApiDbContext>(options => options.UseSqlServer(connectionString,
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_ApexPostApi")));

builder.Services.AddScoped<ShipmentMetadataStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IShipmentService, ShipmentService>();
builder.Services.AddSingleton<IPartnerApiKeyValidator, PartnerApiKeyValidator>();
builder.Services.AddSingleton<JwtTokenIssuer>();
builder.Services.AddSingleton<IPasswordService, Pbkdf2PasswordService>();
builder.Services.AddScoped<IStaffLoginService, StaffLoginService>();
builder.Services.AddSingleton<BoundedReplayCache>();

var app = builder.Build();

if (app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", app.Environment.IsDevelopment()))
{
    await using var migrationScope = app.Services.CreateAsyncScope();
    await migrationScope.ServiceProvider.GetRequiredService<ApexPostDbContext>().Database.MigrateAsync();
    await migrationScope.ServiceProvider.GetRequiredService<ApexPostApiDbContext>().Database.MigrateAsync();
}

// ---- Pipeline (order matters) ----
// 0. Week 6: correlation ID + one structured summary event per request, then browser security headers.
app.UseApexPostRequestLogging();
app.UseMiddleware<ApiSecurityHeadersMiddleware>();
// 1. Exception handler first so it catches failures from everything after it.
app.UseExceptionHandler();
// 2. Empty error responses (404 from routing, 405, 415) get a ProblemDetails body.
app.UseStatusCodePages();
// 3. Production enforces HTTPS. Development also serves HTTP for Android emulators,
// which cannot validate the host's localhost development certificate at 10.0.2.2.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
// 4. Routing selects the endpoint so the next middleware can read its metadata.
app.UseRouting();
// 4b. Endpoint-specific rate limits (sign-in).
app.UseRateLimiter();
// 5. Partner X-Api-Key check (only endpoints marked [RequirePartnerApiKey]).
app.UseMiddleware<PartnerApiKeyMiddleware>();
// 6. JWT authentication, then role-based authorization.
app.UseAuthentication();
app.UseApexPostUserLogContext();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    // Documentation is a Development convenience only. Hiding it elsewhere is not a security control;
    // every endpoint is still protected by authentication/authorization or the partner key.
    app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.SwaggerEndpoint("/openapi/v1.json", "v1 (deprecated)");
        options.SwaggerEndpoint("/openapi/v2.json", "v2");
        options.EnablePersistAuthorization();
    });

    // Development-only token issuer used instead of a real identity provider (see SECURITY.md).
    app.MapPost("/dev/token", (DevTokenRequest request, JwtTokenIssuer issuer) =>
    {
        if (request.Role is not (ApiRoles.Courier or ApiRoles.Admin))
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid role",
                detail: "Role must be Courier or Admin.");
        if (request.Role == ApiRoles.Courier && string.IsNullOrWhiteSpace(request.CourierId))
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "courierId required",
                detail: "Courier tokens must carry a courierId claim.");

        var lifetime = TimeSpan.FromMinutes(Math.Clamp(request.LifetimeMinutes ?? 60, 1, 480));
        var subject = request.Subject ?? request.CourierId ?? "dev-admin";
        Claim[] extraClaims = string.IsNullOrWhiteSpace(request.CourierId) ? [] : [new Claim(ApiClaims.CourierId, request.CourierId)];
        var token = issuer.Issue(subject, subject, request.Role, extraClaims, lifetime);
        return Results.Ok(new DevTokenResponse(token.AccessToken, "Bearer", token.ExpiresInSeconds));
    }).AllowAnonymous().ExcludeFromDescription();
}

app.MapFaultScenarios();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();
app.MapFallback("/api/{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound,
    title: "API route not found", detail: "Check the version segment and the tracking number format (APX-12345678)."));

app.Run();

/// <summary>Entry point; partial so WebApplicationFactory&lt;Program&gt; can host the API in tests.</summary>
public partial class Program
{
    protected Program()
    {
    }
}

/// <summary>Development token request. Role is Courier or Admin; couriers also need a courierId.</summary>
public sealed record DevTokenRequest(string Role, string? CourierId, string? Subject = null, int? LifetimeMinutes = null);

/// <summary>Development token response.</summary>
public sealed record DevTokenResponse(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("token_type")] string TokenType,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int ExpiresIn);
