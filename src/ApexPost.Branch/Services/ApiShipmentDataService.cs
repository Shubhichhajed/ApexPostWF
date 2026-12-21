using System.Net.Http.Headers;
using System.Text.Json;
using ApexPost.Branch.Models;
using ApexPost.Client.Generated;

namespace ApexPost.Branch.Services;

public class ApiShipmentDataService : IShipmentDataService
{
    private readonly HttpClient _httpClient;
    private readonly IApexPostClient _client;

    public ApiShipmentDataService(Uri baseAddress)
    {
        ApiAddress = baseAddress;
        _httpClient = new HttpClient { BaseAddress = baseAddress };
        _client = new ApexPostClient(_httpClient);
    }

    public Uri ApiAddress { get; }
    public string? AccessToken { get; private set; }
    public string? DisplayName { get; private set; }
    public string? Role { get; private set; }

    public async Task<SignInResult> SignInAsync(string email, string password)
    {
        try
        {
            var response = await _client.LoginAsync(new LoginRequest { Email = email, Password = password });
            AccessToken = response.AccessToken;
            DisplayName = response.DisplayName;
            Role = response.Role;
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
            return new SignInResult(true);
        }
        catch (ApexPostApiException ex) { throw Map(ex); }
        catch (HttpRequestException) { throw new AppApiException(0, "Can't reach the server"); }
    }

    public void SignOut()
    {
        AccessToken = null; DisplayName = null; Role = null;
        _httpClient.DefaultRequestHeaders.Authorization = null;
    }

    public async Task<PagedResult<ShipmentModel>> GetShipmentsAsync(int page, int pageSize, string? status, string? city)
    {
        return await ExecuteAsync(async () =>
        {
            var result = await _client.ListShipmentsV2Async(page, pageSize, status, city);
            return new PagedResult<ShipmentModel>(result.Items?.Select(Map).ToList() ?? new List<ShipmentModel>(),
                result.Page, result.PageSize, result.Total, result.TotalPages, result.HasNextPage, result.HasPreviousPage);
        });
    }

    public async Task<ShipmentModel> GetShipmentAsync(string trackingNumber) =>
        await ExecuteAsync(async () => Map(await _client.GetShipmentV2Async(trackingNumber)));

    public async Task<IReadOnlyList<ScanModel>> GetScansAsync(string trackingNumber) =>
        await ExecuteAsync(async () =>
        {
            var result = await _client.GetScanHistoryV2Async(trackingNumber);
            return (IReadOnlyList<ScanModel>)(result.Scans?.Select(s => new ScanModel
            {
                ScanType = s.ScanType,
                Location = s.Location,
                ScannedAtUtc = s.ScannedAtUtc,
                Notes = s.Notes
            }).ToList() ?? new List<ScanModel>());
        });

    public async Task<ShipmentModel> CreateAsync(ShipmentEditModel shipment) =>
        await ExecuteAsync(async () => Map(await _client.CreateShipmentV2Async(new CreateShipmentRequest
        {
            TrackingNumber = shipment.TrackingNumber,
            Weight = shipment.Weight,
            RecipientName = shipment.RecipientName,
            RecipientPhone = shipment.RecipientPhone,
            RecipientAddress = shipment.RecipientAddress,
            RecipientCity = shipment.RecipientCity,
            Notes = shipment.Notes
        })));

    public async Task<ShipmentModel> UpdateAsync(string trackingNumber, ShipmentEditModel shipment) =>
        await ExecuteAsync(async () => Map(await _client.UpdateShipmentV2Async(trackingNumber, new UpdateShipmentRequest
        {
            RecipientName = shipment.RecipientName,
            RecipientPhone = shipment.RecipientPhone,
            RecipientAddress = shipment.RecipientAddress,
            RecipientCity = shipment.RecipientCity,
            Weight = shipment.Weight,
            Notes = shipment.Notes
        })));

    public async Task UpdateStatusAsync(string trackingNumber, string status) =>
        await ExecuteAsync(async () => await _client.UpdateShipmentStatusV2Async(trackingNumber, new UpdateStatusRequest { Status = status }));

    public async Task DeleteAsync(string trackingNumber) =>
        await ExecuteAsync(async () => await _client.DeleteShipmentV2Async(trackingNumber));

    private async Task ExecuteAsync(Func<Task> action)
    {
        try { await action(); }
        catch (ApexPostApiException ex) { throw Map(ex); }
        catch (HttpRequestException) { throw new AppApiException(0, "Can't reach the server"); }
    }

    private async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
    {
        try { return await action(); }
        catch (ApexPostApiException ex) { throw Map(ex); }
        catch (HttpRequestException) { throw new AppApiException(0, "Can't reach the server"); }
    }

    private static AppApiException Map(ApexPostApiException ex)
    {
        if (ex.StatusCode == 401) { return new AppApiException(401, "Session expired"); }
        if (ex.StatusCode == 403) { return new AppApiException(403, "You don't have permission"); }
        if (ex.StatusCode == 404) { return new AppApiException(404, "Shipment not found"); }
        if (ex.StatusCode == 429) { return new AppApiException(429, "Too many attempts"); }

        if (ex.StatusCode == 400)
        {
            try
            {
                var validation = JsonSerializer.Deserialize<ValidationProblemDetails>(ex.Response ?? "{}", new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var errors = validation?.Errors?.ToDictionary(p => p.Key, p => p.Value.ToArray())
                    ?? new Dictionary<string, string[]>();
                return new AppApiException(400, validation?.Title ?? "Fix the highlighted fields", errors);
            }
            catch { return new AppApiException(400, "Fix the highlighted fields"); }
        }

        string message = ex.StatusCode == 409 ? "The operation conflicts with the shipment's current state" : "The server couldn't complete the request";
        try
        {
            var details = JsonSerializer.Deserialize<ProblemDetails>(ex.Response ?? "{}", new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (!string.IsNullOrWhiteSpace(details?.Detail)) { message = details.Detail; }
        }
        catch { }
        return new AppApiException(ex.StatusCode, message);
    }

    private static ShipmentModel Map(ShipmentResponseV2 value) => new()
    {
        TrackingNumber = value.TrackingNumber,
        Status = value.Status.ToString(),
        Weight = value.Weight,
        RecipientName = value.Recipient?.Name ?? "",
        RecipientPhone = value.Recipient?.Phone ?? "",
        RecipientAddress = value.Recipient?.Address ?? "",
        RecipientCity = value.Recipient?.City ?? "",
        Notes = value.Notes,
        CreatedAtUtc = value.CreatedAtUtc
    };
}
