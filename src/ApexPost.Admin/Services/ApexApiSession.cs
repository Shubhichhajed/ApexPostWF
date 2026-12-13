using ApexPost.Admin.Security;
using ApexPost.Client.Generated;
using Microsoft.AspNetCore.Components.Authorization;

namespace ApexPost.Admin.Services;

/// <summary>Thrown when the signed-in user's API token is missing or has expired.</summary>
public sealed class SessionExpiredException() : Exception("Your session has expired. Please sign in again.");

/// <summary>
/// Hands out the generated <see cref="IApexPostClient"/> with the current user's bearer token.
/// Scoped per circuit: the token is read from the circuit's authentication state on every call, so an expired
/// token is caught here before a request is even sent. (A DelegatingHandler is not used because handlers live
/// in the HttpClientFactory's own scope and cannot see the circuit's user.)
/// </summary>
public sealed class ApexApiSession(IHttpClientFactory httpClientFactory, AuthenticationStateProvider authenticationStateProvider,
    TimeProvider time)
{
    public const string HttpClientName = "ApexApi";

    /// <summary>Client without credentials: used only for POST /api/v2/auth/login.</summary>
    public IApexPostClient CreateAnonymousClient() => new ApexPostClient(httpClientFactory.CreateClient(HttpClientName));

    /// <summary>Client that sends "Authorization: Bearer &lt;token&gt;" for the signed-in user.</summary>
    public async Task<IApexPostClient> GetClientAsync()
    {
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
        var token = SessionClaims.GetAccessToken(state.User);
        if (string.IsNullOrEmpty(token) || SessionClaims.IsExpired(state.User, time.GetUtcNow()))
            throw new SessionExpiredException();

        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return new ApexPostClient(httpClient);
    }
}
