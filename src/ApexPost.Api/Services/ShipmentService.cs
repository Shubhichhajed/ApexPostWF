using ApexPost.Api.Telemetry;
using ApexPost.Domain;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Api.Services;

/// <summary>Business operations for shipments. Controllers contain no business rules.</summary>
public sealed class ShipmentService : IShipmentService
{
    private readonly ApexPost.Infrastructure.Data.ApexPostDbContext _dbContext;
    private readonly ShipmentMetadataStore _metadata;
    private readonly TimeProvider _time;
    private readonly ILogger<ShipmentService> _logger;

    public ShipmentService(ApexPost.Infrastructure.Data.ApexPostDbContext dbContext,
        ShipmentMetadataStore metadata, TimeProvider time, ILogger<ShipmentService> logger)
    {
        _dbContext = dbContext;
        _metadata = metadata;
        _time = time;
        _logger = logger;
    }

    public async Task<(List<ShipmentDTO> items, int total)> GetShipmentsAsync(int page, int pageSize, string? status, string? city,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(page), "Page must be positive and pageSize must be between 1 and 50.");

        IQueryable<Shipment> query = _dbContext.Shipments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status) || !string.IsNullOrWhiteSpace(city))
        {
            var matchingTrackingNumbers = await _metadata.GetTrackingNumbersAsync(status, city, cancellationToken);
            query = query.Where(x => matchingTrackingNumbers.Contains(x.Id));
        }

        var total = await query.CountAsync(cancellationToken);
        var pageEntities = await query.OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        // Two set-based queries for the whole page: metadata without scans, and only the newest scan per shipment.
        var trackingNumbers = pageEntities.Select(x => x.Id).ToArray();
        var metadata = await _metadata.GetByTrackingNumbersAsync(trackingNumbers, cancellationToken);
        var latestScans = await _metadata.GetLatestScansAsync(trackingNumbers, cancellationToken);
        var items = pageEntities
            .Select(x => Map(x, metadata.GetValueOrDefault(x.Id), latestScans.GetValueOrDefault(x.Id)))
            .ToList();
        return (items, total);
    }

    public async Task<ShipmentDTO?> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Shipments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == trackingNumber, cancellationToken);
        if (entity is null) return null;
        var data = await _metadata.GetAsync(trackingNumber, cancellationToken);
        return Map(entity, data, data?.Scans.MaxBy(x => x.ScannedAtUtc));
    }

    public async Task<ShipmentDTO> CreateShipmentAsync(string trackingNumber, decimal weight, string recipientName,
        string recipientPhone, string recipientAddress, string recipientCity, string? notes,
        CancellationToken cancellationToken = default)
    {
        if (await _dbContext.Shipments.AnyAsync(x => x.Id == trackingNumber, cancellationToken))
            throw new ShipmentConflictException($"Shipment {trackingNumber} already exists.");

        var branchCode = await _dbContext.Branches.AsNoTracking().Select(x => x.Code).FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("No branch is configured. Seed at least one branch before creating shipments.");
        var rate = await _dbContext.ShippingRates.AsNoTracking()
            .Where(x => x.ServiceLevel == ServiceLevel.Standard && x.MaximumWeightKg >= weight)
            .OrderBy(x => x.Zone)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ArgumentException($"No Standard shipping rate is configured for a {weight:0.###} kg parcel.");

        var shipment = new Shipment
        {
            Id = trackingNumber, WeightKg = weight, Kind = ShipmentKind.Parcel,
            ServiceLevel = rate.ServiceLevel, DestinationZone = rate.Zone,
            LengthCm = 1m, WidthCm = 1m, HeightCm = 1m,
            Price = ShipmentPricing.Quote(rate, weight).Total, CreatedAt = _time.GetUtcNow(),
            BranchCode = branchCode
        };
        _dbContext.Shipments.Add(shipment);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (await _dbContext.Shipments.AsNoTracking().AnyAsync(x => x.Id == trackingNumber, cancellationToken))
                throw new ShipmentConflictException($"Shipment {trackingNumber} already exists.");
            throw;
        }

        var data = new ShipmentMetadata
        {
            TrackingNumber = trackingNumber, Status = ShipmentStatusNames.Created, RecipientName = recipientName.Trim(),
            RecipientPhone = recipientPhone.Trim(), RecipientAddress = recipientAddress.Trim(),
            RecipientCity = recipientCity.Trim(), Notes = notes
        };
        await _metadata.SaveAsync(data, cancellationToken);
        _logger.LogInformation("Created shipment {TrackingNumber}", trackingNumber);
        return Map(shipment, data, latestScan: null);
    }

    public async Task<ShipmentDTO> UpdateShipmentAsync(string trackingNumber, decimal weight, string recipientName,
        string recipientPhone, string recipientAddress, string recipientCity, string? notes,
        CancellationToken cancellationToken = default)
    {
        var shipment = await _dbContext.Shipments.SingleOrDefaultAsync(x => x.Id == trackingNumber, cancellationToken)
            ?? throw new ShipmentNotFoundException($"Shipment {trackingNumber} was not found.");
        var data = await _metadata.GetAsync(trackingNumber, cancellationToken) ?? new ShipmentMetadata
        {
            TrackingNumber = trackingNumber, RecipientCity = shipment.DestinationZone
        };
        if (!ShipmentStatusNames.IsCreated(data.Status))
            throw new ShipmentConflictException("Shipment details can only be replaced while status is Created.");

        var rate = await _dbContext.ShippingRates.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Zone == shipment.DestinationZone && x.ServiceLevel == shipment.ServiceLevel && x.MaximumWeightKg >= weight,
            cancellationToken)
            ?? throw new ArgumentException($"No configured shipping rate supports a {weight:0.###} kg parcel for this shipment zone.");
        shipment.WeightKg = weight;
        shipment.Price = ShipmentPricing.Quote(rate, weight).Total;
        data.RecipientName = recipientName.Trim();
        data.RecipientPhone = recipientPhone.Trim();
        data.RecipientAddress = recipientAddress.Trim();
        data.RecipientCity = recipientCity.Trim();
        data.Notes = notes;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _metadata.SaveAsync(data, cancellationToken);
        _logger.LogInformation("Updated shipment {TrackingNumber}", trackingNumber);
        return Map(shipment, data, data.Scans.MaxBy(x => x.ScannedAtUtc));
    }

    public async Task<ShipmentDTO> UpdateShipmentStatusAsync(string trackingNumber, string newStatus,
        CancellationToken cancellationToken = default)
    {
        var shipment = await _dbContext.Shipments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == trackingNumber, cancellationToken)
            ?? throw new ShipmentNotFoundException($"Shipment {trackingNumber} was not found.");
        var data = await _metadata.GetAsync(trackingNumber, cancellationToken) ?? new ShipmentMetadata
        {
            TrackingNumber = trackingNumber, RecipientCity = shipment.DestinationZone
        };
        var previous = data.Status;
        data.Status = ShipmentStatusRules.Apply(data.Status, newStatus);
        await _metadata.SaveAsync(data, cancellationToken);
        _logger.LogInformation("Shipment {TrackingNumber} moved from {PreviousStatus} to {Status}", trackingNumber, previous, data.Status);
        return Map(shipment, data, data.Scans.MaxBy(x => x.ScannedAtUtc));
    }

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        var shipment = await _dbContext.Shipments.SingleOrDefaultAsync(x => x.Id == trackingNumber, cancellationToken)
            ?? throw new ShipmentNotFoundException($"Shipment {trackingNumber} was not found.");
        var data = await _metadata.GetAsync(trackingNumber, cancellationToken);
        if (data is not null && !ShipmentStatusNames.IsCreated(data.Status))
            throw new ShipmentConflictException("A shipment can only be deleted while its status is Created.");
        _dbContext.Shipments.Remove(shipment);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _metadata.DeleteAsync(trackingNumber, cancellationToken);
        _logger.LogInformation("Deleted shipment {TrackingNumber}", trackingNumber);
    }

    /// <summary>
    /// Week 6: the loop body, the outcome switch and the "metadata missing" set-up were moved into small methods
    /// (each testable on its own), and the method now records a custom span and the scan-batch metrics.
    /// </summary>
    public async Task<ScanUploadResult> UploadScansAsync(string trackingNumber, List<OfflineScanUpload> scans,
        CancellationToken cancellationToken = default)
    {
        using var activity = ApiTelemetry.ActivitySource.StartActivity("ScanUpload.Process");
        activity?.SetTag("apexpost.tracking_number", trackingNumber);
        activity?.SetTag("apexpost.scans.received", scans.Count);

        await EnsureMetadataExistsAsync(trackingNumber, cancellationToken);

        var result = new ScanUploadResult();
        var now = _time.GetUtcNow();
        foreach (var scan in scans)
            await ProcessScanAsync(trackingNumber, scan, now, result, cancellationToken);

        activity?.SetTag("apexpost.scans.accepted", result.Accepted);
        activity?.SetTag("apexpost.scans.duplicates", result.DuplicatesSkipped);
        activity?.SetTag("apexpost.scans.rejected", result.Rejected);
        ApiTelemetry.RecordScanBatch(result);
        _logger.LogInformation("Scan upload for {TrackingNumber}: accepted={Accepted}, duplicates={Duplicates}, rejected={Rejected}",
            trackingNumber, result.Accepted, result.DuplicatesSkipped, result.Rejected);
        return result;
    }

    public async Task<List<ScanDTO>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        if (!await _dbContext.Shipments.AsNoTracking().AnyAsync(x => x.Id == trackingNumber, cancellationToken))
            throw new ShipmentNotFoundException($"Shipment {trackingNumber} was not found.");
        var data = await _metadata.GetAsync(trackingNumber, cancellationToken);
        return (data?.Scans ?? []).OrderByDescending(x => x.ScannedAtUtc).Select(ToScanDto).ToList();
    }

    /// <summary>Scans may arrive for a shipment created by the Week 3 counter app, which has no API metadata yet.</summary>
    private async Task EnsureMetadataExistsAsync(string trackingNumber, CancellationToken cancellationToken)
    {
        var shipment = await _dbContext.Shipments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == trackingNumber, cancellationToken)
            ?? throw new ShipmentNotFoundException($"Shipment {trackingNumber} was not found.");
        if (!await _metadata.ExistsAsync(trackingNumber, cancellationToken))
            await _metadata.SaveAsync(new ShipmentMetadata { TrackingNumber = trackingNumber, RecipientCity = shipment.DestinationZone }, cancellationToken);
    }

    private async Task ProcessScanAsync(string trackingNumber, OfflineScanUpload scan, DateTimeOffset now,
        ScanUploadResult result, CancellationToken cancellationToken)
    {
        var reason = ScanUploadRules.Validate(scan, now);
        if (reason is not null)
        {
            result.Reject(scan.ScanId, reason);
            return;
        }

        var insertResult = await _metadata.TryAddScanAsync(trackingNumber, new ApiScanRecord
        {
            ScanId = scan.ScanId, ScanType = scan.ScanType, CourierId = scan.CourierId,
            Location = scan.Location, ScannedAtUtc = scan.ScannedAtUtc.ToUniversalTime(), Notes = scan.Notes
        }, cancellationToken);
        ScanInsertOutcomes.Apply(result, scan.ScanId, insertResult);
    }

    private static ShipmentDTO Map(Shipment shipment, ShipmentMetadata? data, ApiScanRecord? latestScan) => new()
    {
        Id = shipment.Id, TrackingNumber = shipment.Id, Status = data?.Status ?? ShipmentStatusNames.Created,
        Weight = shipment.WeightKg, RecipientName = data?.RecipientName ?? string.Empty,
        RecipientPhone = data?.RecipientPhone ?? string.Empty, RecipientAddress = data?.RecipientAddress ?? string.Empty,
        RecipientCity = data?.RecipientCity ?? shipment.DestinationZone, Notes = data?.Notes,
        CreatedAtUtc = shipment.CreatedAt.UtcDateTime,
        LatestScan = latestScan is null ? null : ToScanDto(latestScan)
    };

    private static ScanDTO ToScanDto(ApiScanRecord scan) => new()
    {
        Id = scan.ScanId, ScanType = scan.ScanType, CourierId = scan.CourierId,
        Location = scan.Location, ScannedAtUtc = scan.ScannedAtUtc, Notes = scan.Notes
    };
}
