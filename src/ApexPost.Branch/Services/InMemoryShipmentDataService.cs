using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public class InMemoryShipmentDataService : IShipmentDataService
{
    private readonly List<ShipmentModel> _shipments = new()
    {
        new ShipmentModel { TrackingNumber = "APX-00000001", Status = "Created", Weight = 2.5, RecipientName = "Asha Patel", RecipientPhone = "555-0101", RecipientAddress = "10 Market Road", RecipientCity = "Mumbai", CreatedAtUtc = DateTimeOffset.UtcNow },
        new ShipmentModel { TrackingNumber = "APX-00000002", Status = "InTransit", Weight = 5, RecipientName = "Rahul Shah", RecipientPhone = "555-0102", RecipientAddress = "42 Lake View", RecipientCity = "Pune", CreatedAtUtc = DateTimeOffset.UtcNow }
    };

    public Uri ApiAddress => ApiBaseAddress.Current;
    public string? AccessToken { get; private set; } = "in-memory";
    public string? DisplayName { get; private set; } = "Branch Staff";
    public string? Role { get; private set; } = "Manager";

    public Task<SignInResult> SignInAsync(string email, string password) { AccessToken = "in-memory"; DisplayName = email; return Task.FromResult(new SignInResult(true)); }
    public void SignOut() { AccessToken = null; DisplayName = null; Role = null; }
    public Task<PagedResult<ShipmentModel>> GetShipmentsAsync(int page, int pageSize, string? status, string? city)
    {
        var items = _shipments.Where(s => string.IsNullOrEmpty(status) || s.Status == status)
            .Where(s => string.IsNullOrEmpty(city) || s.RecipientCity.Contains(city, StringComparison.OrdinalIgnoreCase)).ToList();
        var pageItems = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var totalPages = Math.Max(1, (int)Math.Ceiling(items.Count / (double)pageSize));
        return Task.FromResult(new PagedResult<ShipmentModel>(pageItems, page, pageSize, items.Count, totalPages, page < totalPages, page > 1));
    }
    public Task<ShipmentModel> GetShipmentAsync(string trackingNumber) => Task.FromResult(_shipments.First(s => s.TrackingNumber == trackingNumber));
    public Task<IReadOnlyList<ScanModel>> GetScansAsync(string trackingNumber) => Task.FromResult<IReadOnlyList<ScanModel>>(new[] { new ScanModel { ScanType = "Sorted", Location = "Central Hub", ScannedAtUtc = DateTimeOffset.UtcNow } });
    public Task<ShipmentModel> CreateAsync(ShipmentEditModel shipment) { var item = new ShipmentModel { TrackingNumber = shipment.TrackingNumber, Weight = shipment.Weight, RecipientName = shipment.RecipientName, RecipientPhone = shipment.RecipientPhone, RecipientAddress = shipment.RecipientAddress, RecipientCity = shipment.RecipientCity, Notes = shipment.Notes, Status = "Created" }; _shipments.Add(item); return Task.FromResult(item); }
    public Task<ShipmentModel> UpdateAsync(string trackingNumber, ShipmentEditModel shipment) { var item = _shipments.First(s => s.TrackingNumber == trackingNumber); item.Weight = shipment.Weight; item.RecipientName = shipment.RecipientName; item.RecipientPhone = shipment.RecipientPhone; item.RecipientAddress = shipment.RecipientAddress; item.RecipientCity = shipment.RecipientCity; item.Notes = shipment.Notes; return Task.FromResult(item); }
    public Task UpdateStatusAsync(string trackingNumber, string status) { _shipments.First(s => s.TrackingNumber == trackingNumber).Status = status; return Task.CompletedTask; }
    public Task DeleteAsync(string trackingNumber) { _shipments.RemoveAll(s => s.TrackingNumber == trackingNumber); return Task.CompletedTask; }
}
