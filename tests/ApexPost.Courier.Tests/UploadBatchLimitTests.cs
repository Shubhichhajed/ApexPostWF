using System.Net;
using System.Text.Json;
using ApexPost.Courier.Api;
using ApexPost.Courier.Offline;
using ApexPost.Courier.Sync;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApexPost.Courier.Tests;

/// <summary>
/// Regression tests for DEBUGGING-LOG.md investigation 1: the 101st pending scan for one shipment made the
/// request exceed the API's 100-scan limit, and the resulting 400 marked every scan in the group as Rejected.
/// </summary>
public sealed class UploadBatchLimitTests
{
    [Fact]
    public async Task UploadScansAsync_101ScansForOneShipment_SendsTwoRequestsAndRejectsNothing()
    {
        // Arrange: the stub behaves like the API, returning 400 for more than 100 scans.
        var stub = new StubHandler((request, _) =>
        {
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            var count = JsonDocument.Parse(body).RootElement.GetProperty("scans").GetArrayLength();
            return count > 100
                ? StubHandler.Json(HttpStatusCode.BadRequest,
                    """{"title":"One or more validation errors occurred.","status":400,"errors":{"Scans":["The field Scans must be a string or array type with a maximum length of '100'."]}}""",
                    "application/problem+json")
                : StubHandler.Json(HttpStatusCode.OK,
                    $$"""{"accepted":{{count}},"duplicatesSkipped":0,"rejected":0,"rejectionReasons":[]}""");
        });
        var uploader = new ApiShipmentUploader(
            new ApexApiClient(new HttpClient(stub) { BaseAddress = new Uri("https://api.test/") }),
            NullLogger<ApiShipmentUploader>.Instance);
        var scans = Enumerable.Range(0, 101).Select(_ => Scan("APX-12345678")).ToList();

        // Act
        var result = await uploader.UploadScansAsync(scans);

        // Assert
        Assert.Equal(2, stub.Calls);
        Assert.Equal(101, result.Outcomes.Count);
        Assert.DoesNotContain(result.Outcomes.Values, outcome => outcome == ScanSyncOutcome.Rejected);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(250, 3)]
    public void SplitIntoRequests_OneShipment_NeverExceedsTheApiLimit(int scanCount, int expectedRequests)
    {
        // Arrange
        var scans = Enumerable.Range(0, scanCount).Select(_ => Scan("APX-12345678")).ToList();

        // Act
        var requests = ApiShipmentUploader.SplitIntoRequests(scans).ToList();

        // Assert
        Assert.Equal(expectedRequests, requests.Count);
        Assert.All(requests, request => Assert.InRange(request.Batch.Count, 1, ApiShipmentUploader.MaxScansPerRequest));
        Assert.Equal(scanCount, requests.Sum(request => request.Batch.Count));
    }

    [Fact]
    public void SplitIntoRequests_TwoShipments_GroupsByTrackingNumberIgnoringCase()
    {
        // Arrange
        ShipmentScan[] scans = [Scan("APX-11111111"), Scan("apx-11111111"), Scan("APX-22222222")];

        // Act
        var requests = ApiShipmentUploader.SplitIntoRequests(scans).ToList();

        // Assert
        Assert.Equal(2, requests.Count);
        Assert.Equal(2, requests.Single(r => r.TrackingNumber == "APX-11111111").Batch.Count);
    }

    private static ShipmentScan Scan(string trackingNumber) => new()
    {
        TrackingNumber = trackingNumber,
        ScanType = ScanType.Pickup,
        CourierId = "courier-demo-01",
        Location = "Indore Hub",
        ScannedAtUtc = DateTime.UtcNow.AddMinutes(-5)
    };
}
