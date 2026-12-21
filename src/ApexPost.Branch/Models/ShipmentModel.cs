namespace ApexPost.Branch.Models;

public class ShipmentModel
{
    public string TrackingNumber { get; set; } = string.Empty;
    public string Status { get; set; } = "Created";
    public double Weight { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public string RecipientAddress { get; set; } = string.Empty;
    public string RecipientCity { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class ScanModel
{
    public string ScanType { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateTimeOffset ScannedAtUtc { get; set; }
    public string? Notes { get; set; }
}
