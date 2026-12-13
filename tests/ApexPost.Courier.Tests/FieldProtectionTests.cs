using ApexPost.Courier.Offline;
using ApexPost.Courier.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApexPost.Courier.Tests;

/// <summary>Regression tests for SECURITY-FINDINGS.md A-06 (recipient names stored in plain text on the device).</summary>
public sealed class FieldProtectionTests
{
    private static DataProtectionFieldProtector Protector(IDataProtectionProvider? provider = null) =>
        new(provider ?? new EphemeralDataProtectionProvider(), NullLogger<DataProtectionFieldProtector>.Instance);

    [Fact]
    public void Protect_StoredValue_DoesNotContainThePlaintextAndRoundTrips()
    {
        // Arrange
        var protector = Protector();

        // Act
        var stored = protector.Protect("Signed by Alex Morgan");

        // Assert
        Assert.StartsWith(DataProtectionFieldProtector.Prefix, stored);
        Assert.DoesNotContain("Alex Morgan", stored);
        Assert.Equal("Signed by Alex Morgan", protector.Unprotect(stored));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Protect_EmptyValues_StayEmpty(string? value) =>
        Assert.Equal(value, Protector().Protect(value));

    [Fact]
    public void Unprotect_LegacyPlaintext_IsReturnedUnchanged() =>
        Assert.Equal("old note", Protector().Unprotect("old note"));

    [Fact]
    public void Unprotect_ValueFromAnotherKeyRing_ReturnsPlaceholderInsteadOfThrowing()
    {
        // Arrange: written with one key ring, read with another (keys lost or app reinstalled)
        var stored = Protector().Protect("Signed by Alex Morgan");

        // Act
        var read = Protector().Unprotect(stored);

        // Assert
        Assert.Equal(DataProtectionFieldProtector.Unreadable, read);
    }

    [Fact]
    public void NoFieldProtection_IsTheIdentity() =>
        Assert.Equal("x", NoFieldProtection.Instance.Unprotect(NoFieldProtection.Instance.Protect("x")));
}
