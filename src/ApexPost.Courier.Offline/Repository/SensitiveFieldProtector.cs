namespace ApexPost.Courier.Offline;

/// <summary>
/// Week 6 (MOBILE-SECURITY.md, SECURITY-FINDINGS.md A-06): Couchbase Lite Community Edition has no database
/// encryption, so personal data in a scan (the Notes field holds the recipient's name/signature for Delivered
/// scans) is encrypted field by field before it is written to the device.
/// </summary>
public interface ISensitiveFieldProtector
{
    /// <summary>Returns the value to store; null stays null.</summary>
    string? Protect(string? plaintext);

    /// <summary>Returns the readable value; values written before protection was enabled are returned unchanged.</summary>
    string? Unprotect(string? stored);
}

/// <summary>
/// No protection. Used only by the Part A console harness and storage tests, which hold fictional data;
/// the courier app registers a Data Protection based implementation.
/// </summary>
public sealed class NoFieldProtection : ISensitiveFieldProtector
{
    public static readonly NoFieldProtection Instance = new();

    public string? Protect(string? plaintext) => plaintext;

    public string? Unprotect(string? stored) => stored;
}
