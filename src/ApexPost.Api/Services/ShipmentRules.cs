namespace ApexPost.Api.Services;

/// <summary>Canonical status names stored in the API metadata table.</summary>
public static class ShipmentStatusNames
{
    public const string Created = "Created";

    /// <summary>Details can be replaced, and the shipment deleted, only while it is still Created.</summary>
    public static bool IsCreated(string? status) => string.Equals(status, Created, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Turns the result of one idempotent insert into the upload counters.</summary>
public static class ScanInsertOutcomes
{
    public static void Apply(ScanUploadResult result, string scanId, ScanInsertResult insertResult)
    {
        ArgumentNullException.ThrowIfNull(result);
        switch (insertResult)
        {
            case ScanInsertResult.Inserted:
                result.Accepted++;
                break;
            case ScanInsertResult.Duplicate:
                result.DuplicatesSkipped++;
                break;
            case ScanInsertResult.IdBelongsToAnotherShipment:
                result.Reject(scanId, "scan ID is already associated with another shipment.");
                break;
            default:
                result.Reject(scanId, "shipment metadata could not be updated.");
                break;
        }
    }
}

/// <summary>
/// Allowed shipment status transitions. Kept as a pure function (no database, no clock) so every
/// transition can be checked by a fast parameterised unit test.
/// </summary>
public static class ShipmentStatusRules
{
    private static readonly IReadOnlyDictionary<string, string[]> AllowedTransitions =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [ShipmentStatusNames.Created] = ["PickedUp"],
            ["PickedUp"] = ["InTransit"],
            ["InTransit"] = ["OutForDelivery"],
            ["OutForDelivery"] = ["Delivered", "Failed"]
        };

    /// <summary>True when a shipment in <paramref name="currentStatus"/> may move to <paramref name="nextStatus"/>.</summary>
    public static bool CanTransition(string? currentStatus, string? nextStatus) =>
        currentStatus is not null && nextStatus is not null
        && AllowedTransitions.TryGetValue(currentStatus, out var allowed)
        && allowed.Contains(nextStatus, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the next status in its canonical spelling, or throws when the move is not allowed.</summary>
    public static string Apply(string currentStatus, string nextStatus)
    {
        if (!CanTransition(currentStatus, nextStatus))
            throw new ShipmentConflictException($"Status transition from {currentStatus} to {nextStatus} is not allowed.");
        return AllowedTransitions[currentStatus].First(x => string.Equals(x, nextStatus, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Server-side checks for one uploaded scan. The current time is passed in (from <see cref="TimeProvider"/>)
/// instead of reading DateTime.UtcNow, so the "not in the future" rule is deterministic in tests.
/// </summary>
public static class ScanUploadRules
{
    /// <summary>Tolerance for small clock differences between the courier device and the server.</summary>
    public static readonly TimeSpan AllowedClockSkew = TimeSpan.FromSeconds(5);

    private static readonly HashSet<string> ScanTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Pickup", "InTransit", "Delivered", "Failed" };

    /// <summary>Returns the reason the scan is rejected, or null when it is valid.</summary>
    public static string? Validate(OfflineScanUpload scan, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(scan);
        if (string.IsNullOrWhiteSpace(scan.ScanId) || !scan.ScanId.StartsWith("scan::", StringComparison.Ordinal) ||
            !Guid.TryParse(scan.ScanId[6..], out _)) return "ScanId must use scan::{Guid} format.";
        if (!ScanTypes.Contains(scan.ScanType)) return $"Unsupported scan type '{scan.ScanType}'.";
        if (string.IsNullOrWhiteSpace(scan.CourierId)) return "CourierId is required.";
        if (string.IsNullOrWhiteSpace(scan.Location)) return "Location is required.";
        if (scan.ScannedAtUtc == default) return "Scan timestamp is required.";
        if (ToUtc(scan.ScannedAtUtc) > nowUtc.UtcDateTime + AllowedClockSkew) return "Scan timestamp cannot be in the future.";
        if (string.Equals(scan.ScanType, "Delivered", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(scan.Notes))
            return "Delivered scans must include recipient signature/name in Notes.";
        return null;
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
