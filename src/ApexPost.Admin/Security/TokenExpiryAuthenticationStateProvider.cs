using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace ApexPost.Admin.Security;

/// <summary>
/// A Blazor circuit can outlive the token it started with. Every 30 seconds this provider re-checks the token
/// expiry; once it has expired the circuit's user becomes anonymous, AuthorizeRouteView re-renders and the
/// user is sent to the login page (see RedirectToLogin).
/// </summary>
public sealed class TokenExpiryAuthenticationStateProvider(ILoggerFactory loggerFactory, TimeProvider time)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromSeconds(30);

    protected override Task<bool> ValidateAuthenticationStateAsync(AuthenticationState authenticationState,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authenticationState);
        return Task.FromResult(!SessionClaims.IsExpired(authenticationState.User, time.GetUtcNow()));
    }
}
