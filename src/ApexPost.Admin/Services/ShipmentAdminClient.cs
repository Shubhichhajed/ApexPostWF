using ApexPost.Client.Generated;

namespace ApexPost.Admin.Services;

/// <summary>Filters and paging for the shipment list (bound to the page's query string).</summary>
public sealed record ShipmentQuery(int Page = 1, int PageSize = ShipmentQuery.DefaultPageSize, string? Status = null, string? City = null)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;

    /// <summary>Clamps values to what the API accepts so a hand-edited URL cannot cause a 400.</summary>
    public ShipmentQuery Normalize() => this with
    {
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, MaxPageSize),
        Status = string.IsNullOrWhiteSpace(Status) ? null : Status.Trim(),
        City = string.IsNullOrWhiteSpace(City) ? null : City.Trim()
    };
}

/// <summary>
/// Shipment and scan operations for the admin pages. A thin layer over the generated client: it maps the
/// form model to request DTOs and keeps the pages free of HTTP details. Errors are not caught here; pages
/// turn them into messages through <see cref="ApiErrorMapper"/>.
/// </summary>
public sealed class ShipmentAdminClient(ApexApiSession session)
{
    public async Task<PaginatedShipmentsResponseOfShipmentResponseV2> ListAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var normalized = query.Normalize();
        var client = await session.GetClientAsync();
        return await client.ListShipmentsV2Async(normalized.Page, normalized.PageSize,
            normalized.Status ?? string.Empty, normalized.City ?? string.Empty, cancellationToken);
    }

    /// <summary>Total number of shipments, optionally for one status (a page of one item, reading only Total).</summary>
    public async Task<int> CountAsync(string? status, CancellationToken cancellationToken = default)
    {
        var page = await ListAsync(new ShipmentQuery(Page: 1, PageSize: 1, Status: status), cancellationToken);
        return page.Total;
    }

    public async Task<ShipmentResponseV2> GetAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        var client = await session.GetClientAsync();
        return await client.GetShipmentV2Async(trackingNumber, cancellationToken);
    }

    public async Task<ShipmentResponseV2> CreateAsync(ShipmentFormModel model, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        var client = await session.GetClientAsync();
        return await client.CreateShipmentV2Async(new CreateShipmentRequest
        {
            TrackingNumber = model.TrackingNumber.Trim().ToUpperInvariant(),
            Weight = (double)model.Weight,
            RecipientName = model.RecipientName.Trim(),
            RecipientPhone = model.RecipientPhone.Trim(),
            RecipientAddress = model.RecipientAddress.Trim(),
            RecipientCity = model.RecipientCity.Trim(),
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim()
        }, cancellationToken);
    }

    public async Task<ShipmentResponseV2> UpdateAsync(string trackingNumber, ShipmentFormModel model, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        var client = await session.GetClientAsync();
        return await client.UpdateShipmentV2Async(trackingNumber, new UpdateShipmentRequest
        {
            Weight = (double)model.Weight,
            RecipientName = model.RecipientName.Trim(),
            RecipientPhone = model.RecipientPhone.Trim(),
            RecipientAddress = model.RecipientAddress.Trim(),
            RecipientCity = model.RecipientCity.Trim(),
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim()
        }, cancellationToken);
    }

    public async Task<ShipmentResponseV2> UpdateStatusAsync(string trackingNumber, ShipmentStatus nextStatus, CancellationToken cancellationToken = default)
    {
        var client = await session.GetClientAsync();
        return await client.UpdateShipmentStatusV2Async(trackingNumber, new UpdateStatusRequest { Status = nextStatus.ToString() },
            cancellationToken);
    }

    public async Task DeleteAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        var client = await session.GetClientAsync();
        await client.DeleteShipmentV2Async(trackingNumber, cancellationToken);
    }

    public async Task<ScanHistoryResponse> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        var client = await session.GetClientAsync();
        return await client.GetScanHistoryV2Async(trackingNumber, cancellationToken);
    }
}
