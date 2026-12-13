using System.ComponentModel.DataAnnotations;
using ApexPost.Client.Generated;

namespace ApexPost.Admin.Services;

/// <summary>
/// Create/edit form. The rules mirror the API's request DTOs so most mistakes are caught before a round trip;
/// the API remains the authority and its ValidationProblemDetails are shown against the same fields.
/// </summary>
public sealed class ShipmentFormModel
{
    [Required(ErrorMessage = "Tracking number is required.")]
    [RegularExpression(@"^[Aa][Pp][Xx]-\d{8}$", ErrorMessage = "Use the format APX-12345678.")]
    [Display(Name = "Tracking number")]
    public string TrackingNumber { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.1", "70", ErrorMessage = "Weight must be between 0.1 and 70 kg.")]
    [Display(Name = "Weight (kg)")]
    public decimal Weight { get; set; } = 1.0m;

    [Required(ErrorMessage = "Recipient name is required."), StringLength(255)]
    [Display(Name = "Recipient name")]
    public string RecipientName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Recipient phone is required.")]
    [RegularExpression(@"^\+?[0-9 ()\-]{7,20}$", ErrorMessage = "Enter a phone number such as +44 20 7946 0958.")]
    [Display(Name = "Recipient phone")]
    public string RecipientPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Recipient address is required."), StringLength(500, MinimumLength = 5, ErrorMessage = "Address must be 5 to 500 characters.")]
    [Display(Name = "Recipient address")]
    public string RecipientAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Recipient city is required."), StringLength(100)]
    [Display(Name = "Recipient city")]
    public string RecipientCity { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Edit form starting values from the API's v2 representation.</summary>
    public static ShipmentFormModel FromShipment(ShipmentResponseV2 shipment)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        return new ShipmentFormModel
        {
            TrackingNumber = shipment.TrackingNumber ?? string.Empty,
            Weight = (decimal)shipment.Weight,
            RecipientName = shipment.Recipient?.Name ?? string.Empty,
            RecipientPhone = shipment.Recipient?.Phone ?? string.Empty,
            RecipientAddress = shipment.Recipient?.Address ?? string.Empty,
            RecipientCity = shipment.Recipient?.City ?? string.Empty,
            Notes = shipment.Notes
        };
    }
}

/// <summary>The API's status transitions, used only to decide which buttons to offer. The API still enforces them (409).</summary>
public static class ShipmentStatusFlow
{
    private static readonly IReadOnlyDictionary<ShipmentStatus, ShipmentStatus[]> Next = new Dictionary<ShipmentStatus, ShipmentStatus[]>
    {
        [ShipmentStatus.Created] = [ShipmentStatus.PickedUp],
        [ShipmentStatus.PickedUp] = [ShipmentStatus.InTransit],
        [ShipmentStatus.InTransit] = [ShipmentStatus.OutForDelivery],
        [ShipmentStatus.OutForDelivery] = [ShipmentStatus.Delivered, ShipmentStatus.Failed]
    };

    public static IReadOnlyList<ShipmentStatus> NextStatuses(ShipmentStatus current) =>
        Next.TryGetValue(current, out var next) ? next : [];

    /// <summary>Details can be edited and the shipment deleted only while it is Created.</summary>
    public static bool IsEditable(ShipmentStatus current) => current == ShipmentStatus.Created;

    public static string Label(ShipmentStatus status) => status switch
    {
        ShipmentStatus.PickedUp => "Picked up",
        ShipmentStatus.InTransit => "In transit",
        ShipmentStatus.OutForDelivery => "Out for delivery",
        _ => status.ToString()
    };
}
