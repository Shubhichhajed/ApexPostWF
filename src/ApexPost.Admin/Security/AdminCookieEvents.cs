using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ApexPost.Admin.Security;

/// <summary>
/// Cookie events: every request re-checks the JWT expiry inside the cookie. When it has expired the cookie is
/// removed and the redirect to /login carries reason=expired so the page can explain why.
/// </summary>
public static class AdminCookieEvents
{
    public const string ExpiredItemKey = "ApexPost.Admin.SessionExpired";

    public static CookieAuthenticationEvents Create() => new()
    {
        OnValidatePrincipal = async context =>
        {
            var time = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>();
            if (SessionClaims.IsExpired(context.Principal, time.GetUtcNow()))
            {
                context.HttpContext.Items[ExpiredItemKey] = true;
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        },
        OnRedirectToLogin = context =>
        {
            var target = context.HttpContext.Items.ContainsKey(ExpiredItemKey)
                ? AppendQuery(context.RedirectUri, "reason", "expired")
                : context.RedirectUri;
            context.Response.Redirect(target);
            return Task.CompletedTask;
        }
    };

    internal static string AppendQuery(string uri, string name, string value) =>
        uri + (uri.Contains('?', StringComparison.Ordinal) ? "&" : "?") + Uri.EscapeDataString(name) + "=" + Uri.EscapeDataString(value);
}
