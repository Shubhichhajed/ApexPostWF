using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public interface IShipmentDataService
{
    string? AccessToken { get; }
    string? DisplayName { get; }
    string? Role { get; }
    Uri ApiAddress { get; }
    Task<SignInResult> SignInAsync(string email, string password);
    void SignOut();
    Task<PagedResult<ShipmentModel>> GetShipmentsAsync(int page, int pageSize, string? status, string? city);
    Task<ShipmentModel> GetShipmentAsync(string trackingNumber);
    Task<IReadOnlyList<ScanModel>> GetScansAsync(string trackingNumber);
    Task<ShipmentModel> CreateAsync(ShipmentEditModel shipment);
    Task<ShipmentModel> UpdateAsync(string trackingNumber, ShipmentEditModel shipment);
    Task UpdateStatusAsync(string trackingNumber, string status);
    Task DeleteAsync(string trackingNumber);
}

public record SignInResult(bool Succeeded, string? Message = null);
public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total, int TotalPages, bool HasNextPage, bool HasPreviousPage);

public class ShipmentEditModel
{
    public string TrackingNumber { get; set; } = string.Empty;
    public double Weight { get; set; } = 1;
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public string RecipientAddress { get; set; } = string.Empty;
    public string RecipientCity { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
