// DEBUGGING-LOG.md, investigation 1 - reproduction test for the code BEFORE the fix (commit 53653df~1).
// Not part of any project. tools/week6/reproduce-101st-scan.ps1 copies it into a temporary worktree of the
// pre-fix commit so the bug can be stepped through with a conditional breakpoint.
using System.Net;
using System.Text.Json;
using ApexPost.Courier.Api;
using ApexPost.Courier.Offline;
using ApexPost.Courier.Sync;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApexPost.Courier.Tests;

public sealed class Upload101ScansRepro
{
    [Fact]
    public async Task UploadScansAsync_101ScansForOneShipment_ShouldNotRejectAnything()
    {
        var stub = new StubHandler((request, _) =>
        {
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            var count = JsonDocument.Parse(body).RootElement.GetProperty("scans").GetArrayLength();
            return count > 100
                ? StubHandler.Json(HttpStatusCode.BadRequest,
                    """{"title":"One or more validation errors occurred.","status":400,"errors":{"Scans":["The field Scans must be a string or array type with a maximum length of '100'."]}}""",
                    "application/problem+json")
                : StubHandler.Json(HttpStatusCode.OK, $$"""{"accepted":{{count}},"duplicatesSkipped":0,"rejected":0,"rejectionReasons":[]}""");
        });
        var uploader = new ApiShipmentUploader(new ApexApiClient(new HttpClient(stub) { BaseAddress = new Uri("https://api.test/") }),
            NullLogger<ApiShipmentUploader>.Instance);
        var scans = Enumerable.Range(0, 101).Select(i => new ShipmentScan
        {
            TrackingNumber = "APX-12345678", ScanType = ScanType.InTransit, CourierId = "courier-demo-01",
            Location = $"Hub {i}", ScannedAtUtc = DateTime.UtcNow.AddMinutes(-i - 1)
        }).ToList();

        var result = await uploader.UploadScansAsync(scans);

        // Fails before the fix: all 101 outcomes are Rejected because the single request had 101 scans.
        Assert.DoesNotContain(result.Outcomes.Values, outcome => outcome == ScanSyncOutcome.Rejected);
    }
}
