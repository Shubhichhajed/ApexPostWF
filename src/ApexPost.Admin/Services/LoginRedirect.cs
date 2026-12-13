using Microsoft.AspNetCore.Components;

namespace ApexPost.Admin.Services;

/// <summary>Builds login links and validates ReturnUrl so the login page cannot be used as an open redirect.</summary>
public static class LoginRedirect
{
    public static string For(NavigationManager navigation, bool expired)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        var returnUrl = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        var reason = expired ? "reason=expired&" : string.Empty;
        return $"login?{reason}ReturnUrl={Uri.EscapeDataString(SafeReturnUrl(returnUrl))}";
    }

    /// <summary>Only local paths ("/shipments"), never "//evil.example", "https://...", "/\\evil" or the login page itself.</summary>
    public static string SafeReturnUrl(string? returnUrl) => IsLocal(returnUrl) && !IsLoginPage(returnUrl!) ? returnUrl! : "/";

    public static bool IsLocal(string? url)
    {
        if (string.IsNullOrEmpty(url) || url[0] != '/')
            return false;
        if (url.Length > 1 && (url[1] == '/' || url[1] == '\\'))
            return false;
        return !url.Any(char.IsControl) && !url.Contains("://", StringComparison.Ordinal);
    }

    private static bool IsLoginPage(string url) =>
        url.Equals("/login", StringComparison.OrdinalIgnoreCase) || url.StartsWith("/login?", StringComparison.OrdinalIgnoreCase);
}
