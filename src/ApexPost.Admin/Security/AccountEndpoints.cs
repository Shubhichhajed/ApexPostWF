using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Admin.Security;

/// <summary>Logout is a POST with an antiforgery token (a GET logout link could be triggered by another site).</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        // [FromForm] makes the endpoint form-bound, so UseAntiforgery validates the token automatically.
        endpoints.MapPost("/account/logout", async (HttpContext context, [FromForm] string? reason) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.LocalRedirect(reason == "expired" ? "/login?reason=expired" : "/login?reason=signedout");
        });

        return endpoints;
    }
}
