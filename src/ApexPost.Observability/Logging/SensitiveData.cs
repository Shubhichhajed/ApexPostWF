using System.Text.RegularExpressions;

namespace ApexPost.Observability.Logging;

/// <summary>
/// The rules for what must never reach a log sink. Property names are matched case-insensitively by
/// "contains", so RecipientPhone, X-Api-Key and access_token are all caught by one entry each.
/// </summary>
public static partial class SensitiveData
{
    /// <summary>Replacement written instead of a sensitive value.</summary>
    public const string Mask = "***";

    private static readonly string[] SensitiveNameParts =
    [
        "password", "passwd", "secret", "token", "apikey", "api-key", "api_key", "authorization", "cookie",
        "signingkey", "connectionstring", "email", "phone", "recipient", "address", "signature", "notes"
    ];

    /// <summary>True when a property with this name may hold a credential or personal data.</summary>
    public static bool IsSensitiveName(string? propertyName) =>
        !string.IsNullOrEmpty(propertyName)
        && SensitiveNameParts.Any(part => propertyName.Contains(part, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Removes credentials that can appear inside otherwise harmless text: JWTs, "Bearer ..." values and
    /// "password=..." / "key=..." pairs (for example inside a connection string or an exception message).
    /// </summary>
    public static string RedactSecrets(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        var redacted = JwtPattern().Replace(value, Mask);
        redacted = BearerPattern().Replace(redacted, "Bearer " + Mask);
        return KeyValueSecretPattern().Replace(redacted, match => match.Groups["key"].Value + "=" + Mask);
    }

    /// <summary>True when the text contains something <see cref="RedactSecrets"/> would change.</summary>
    public static bool ContainsSecret(string value) =>
        !string.IsNullOrEmpty(value)
        && (JwtPattern().IsMatch(value) || BearerPattern().IsMatch(value) || KeyValueSecretPattern().IsMatch(value));

    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex JwtPattern();

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9_\-\.=]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex BearerPattern();

    [GeneratedRegex(@"(?<key>password|pwd|apikey|api_key|signingkey|secret)\s*=\s*[^;\s""']+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KeyValueSecretPattern();
}
