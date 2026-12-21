using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class DashboardViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private bool _isBusy; private string _message = string.Empty;
    public DashboardViewModel(IShipmentDataService service) { _service = service; Shipments = new ObservableCollection<ShipmentModel>(); LoadCommand = new AsyncRelayCommand(async _ => await LoadAsync()); }
    public ObservableCollection<ShipmentModel> Shipments { get; }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public int TodayCount { get; private set; }
    public int InTransitCount { get; private set; }
    public int DeliveredCount { get; private set; }
    public int FailedCount { get; private set; }
    public AsyncRelayCommand LoadCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy) { return; } IsBusy = true; Message = string.Empty;
        try
        {
            var result = await _service.GetShipmentsAsync(1, 100, null, null);
            Shipments.Clear();
            foreach (var item in result.Items)
            {
                Shipments.Add(item);
            }
            TodayCount = Shipments.Count(s => s.CreatedAtUtc.Date == DateTimeOffset.UtcNow.Date);
            InTransitCount = Shipments.Count(s => s.Status is "InTransit" or "PickedUp" or "OutForDelivery");
            DeliveredCount = Shipments.Count(s => s.Status == "Delivered"); FailedCount = Shipments.Count(s => s.Status == "Failed");
            RaisePropertyChanged(nameof(TodayCount)); RaisePropertyChanged(nameof(InTransitCount)); RaisePropertyChanged(nameof(DeliveredCount)); RaisePropertyChanged(nameof(FailedCount));
        }
        catch (AppApiException ex) { await HandleApiErrorAsync(ex); }
        catch { Message = "Can't reach the server"; }
        finally { IsBusy = false; }
    }

    private async Task HandleApiErrorAsync(AppApiException ex)
    {
        if (ex.StatusCode == 401) { await ReturnToLoginAsync(ex.Message); } else { Message = ex.Message; }
    }
    public static async Task ReturnToLoginAsync(string message)
    {
        await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage(message)));
    }
}
