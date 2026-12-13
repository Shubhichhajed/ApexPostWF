using System.ComponentModel.DataAnnotations;

namespace ApexPost.Api.Models;

/// <summary>Staff sign-in request used by the admin panel.</summary>
public sealed class LoginRequest
{
    /// <summary>Staff email address.</summary>
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Staff password. Never logged or echoed back.</summary>
    [Required, StringLength(128, MinimumLength = 1)]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Short-lived bearer token for the admin panel.</summary>
public sealed class LoginResponse
{
    /// <summary>JWT to send as "Authorization: Bearer ...".</summary>
    public string AccessToken { get; set; } = string.Empty;
    /// <summary>Always "Bearer".</summary>
    public string TokenType { get; set; } = "Bearer";
    /// <summary>Seconds until the token expires.</summary>
    public int ExpiresIn { get; set; }
    /// <summary>UTC time at which the token expires.</summary>
    public DateTime ExpiresAtUtc { get; set; }
    /// <summary>API role carried by the token: Admin or Manager.</summary>
    public string Role { get; set; } = string.Empty;
    /// <summary>Display name for the signed-in user.</summary>
    public string DisplayName { get; set; } = string.Empty;
}
