using System.Security.Cryptography;
using ApexPost.Courier.Offline;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace ApexPost.Courier.Storage;

/// <summary>
/// Encrypts personal-data fields of offline scans with ASP.NET Core Data Protection (the same key ring as the
/// token store, DPAPI-protected on Windows; on MAUI the key would come from SecureStorage). Stored values carry
/// a "dp1:" prefix so older plaintext values can still be read after an upgrade.
/// </summary>
public sealed class DataProtectionFieldProtector(IDataProtectionProvider provider, ILogger<DataProtectionFieldProtector> logger)
    : ISensitiveFieldProtector
{
    public const string Prefix = "dp1:";
    public const string Unreadable = "[unreadable on this device]";
    private readonly IDataProtector _protector = provider.CreateProtector("ApexPost.Courier.ScanFields.v1");

    public string? Protect(string? plaintext) =>
        string.IsNullOrEmpty(plaintext) ? plaintext : Prefix + _protector.Protect(plaintext);

    public string? Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored) || !stored.StartsWith(Prefix, StringComparison.Ordinal))
            return stored;

        try
        {
            return _protector.Unprotect(stored[Prefix.Length..]);
        }
        catch (CryptographicException)
        {
            // Keys lost or rotated: the scan can still sync, but the notes cannot be read back. Never log the value.
            logger.LogWarning("A protected scan field could not be decrypted with the current key ring");
            return Unreadable;
        }
    }
}
