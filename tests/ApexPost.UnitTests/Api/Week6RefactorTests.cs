using ApexPost.Api.Diagnostics;
using ApexPost.Api.Services;
using Xunit;

namespace ApexPost.UnitTests.Api;

/// <summary>Tests that pin the behaviour of code extracted during the Week 6 Sonar refactoring.</summary>
public sealed class Week6RefactorTests
{
    [Theory]
    [InlineData(ScanInsertResult.Inserted, 1, 0, 0)]
    [InlineData(ScanInsertResult.Duplicate, 0, 1, 0)]
    [InlineData(ScanInsertResult.IdBelongsToAnotherShipment, 0, 0, 1)]
    [InlineData(ScanInsertResult.ShipmentMetadataMissing, 0, 0, 1)]
    public void ScanInsertOutcomes_Apply_UpdatesTheMatchingCounter(ScanInsertResult insert, int accepted, int duplicates, int rejected)
    {
        // Arrange
        var result = new ScanUploadResult();

        // Act
        ScanInsertOutcomes.Apply(result, "scan::3f2504e0-4f89-11d3-9a0c-0305e82c3301", insert);

        // Assert
        Assert.Equal(accepted, result.Accepted);
        Assert.Equal(duplicates, result.DuplicatesSkipped);
        Assert.Equal(rejected, result.Rejected);
        Assert.Equal(rejected, result.RejectionReasons.Count);
    }

    [Fact]
    public void Reject_WritesScanIdColonReason_TheFormatTheCourierClientParses()
    {
        var result = new ScanUploadResult();

        result.Reject("scan::abc", "Scan timestamp cannot be in the future.");

        Assert.Equal("scan::abc: Scan timestamp cannot be in the future.", Assert.Single(result.RejectionReasons));
    }

    [Theory]
    [InlineData("Created", true)]
    [InlineData("created", true)]
    [InlineData("PickedUp", false)]
    [InlineData(null, false)]
    public void IsCreated_IgnoresCase(string? status, bool expected) =>
        Assert.Equal(expected, ShipmentStatusNames.IsCreated(status));

    [Fact]
    public void BoundedReplayCache_ManyAdds_NeverExceedsCapacity()
    {
        // Regression test for DEBUGGING-LOG.md investigation 3 (the unbounded static cache).
        var cache = new BoundedReplayCache(capacity: 8);

        for (var i = 0; i < 1_000; i++)
            cache.Add($"key-{i}", new byte[16]);

        Assert.Equal(8, cache.Count);
    }
}
