using System.Diagnostics;
using System.Diagnostics.Metrics;
using ApexPost.Api.Services;

namespace ApexPost.Api.Telemetry;

/// <summary>
/// Custom telemetry for the API: one ActivitySource for business spans and one Meter for business metrics.
/// Both names are registered with OpenTelemetry in Program.cs. Tags never contain personal data.
/// </summary>
public static class ApiTelemetry
{
    public const string SourceName = "ApexPost.Api";
    public const string MeterName = "ApexPost.Api";

    public static readonly ActivitySource ActivitySource = new(SourceName);
    private static readonly Meter Meter = new(MeterName);

    /// <summary>apexpost.scans.uploaded: scans received in upload batches, tagged with outcome.</summary>
    private static readonly Counter<long> ScansUploaded = Meter.CreateCounter<long>(
        "apexpost.scans.uploaded", unit: "{scan}", description: "Scans received from couriers, by outcome.");

    /// <summary>apexpost.scans.batch_size: number of scans per upload request.</summary>
    private static readonly Histogram<int> ScanBatchSize = Meter.CreateHistogram<int>(
        "apexpost.scans.batch_size", unit: "{scan}", description: "Scans per upload batch.");

    /// <summary>apexpost.auth.logins: admin panel sign-in attempts, tagged with outcome.</summary>
    private static readonly Counter<long> Logins = Meter.CreateCounter<long>(
        "apexpost.auth.logins", unit: "{attempt}", description: "Staff sign-in attempts, by outcome.");

    /// <summary>Records one upload batch: its size and the accepted/duplicate/rejected counts.</summary>
    public static void RecordScanBatch(ScanUploadResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        ScanBatchSize.Record(result.Accepted + result.DuplicatesSkipped + result.Rejected);
        ScansUploaded.Add(result.Accepted, new KeyValuePair<string, object?>("outcome", "accepted"));
        ScansUploaded.Add(result.DuplicatesSkipped, new KeyValuePair<string, object?>("outcome", "duplicate"));
        ScansUploaded.Add(result.Rejected, new KeyValuePair<string, object?>("outcome", "rejected"));
    }

    /// <summary>Records a sign-in attempt outcome (success, invalid_credentials, not_permitted).</summary>
    public static void RecordLogin(string outcome) =>
        Logins.Add(1, new KeyValuePair<string, object?>("outcome", outcome));
}
