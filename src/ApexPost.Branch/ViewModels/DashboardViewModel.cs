using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class DashboardViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private bool _isBusy, _canRetry;
    private string _message = string.Empty;

    public DashboardViewModel(IShipmentDataService service)
    {
        _service = service;
        Shipments = new ObservableCollection<ShipmentModel>();
        LoadCommand = new AsyncRelayCommand(async _ => await LoadAsync());
        NewShipmentCommand = new RelayCommand(async _ => await Shell.Current.GoToAsync("//new-shipment"));
        ViewShipmentsCommand = new RelayCommand(async _ => await Shell.Current.GoToAsync("//shipments"));
    }

    public ObservableCollection<ShipmentModel> Shipments { get; }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public bool CanRetry { get => _canRetry; private set => SetProperty(ref _canRetry, value); }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public int TodayCount { get; private set; }
    public int InTransitCount { get; private set; }
    public int DeliveredCount { get; private set; }
    public int FailedCount { get; private set; }
    public AsyncRelayCommand LoadCommand { get; }
    public RelayCommand NewShipmentCommand { get; }
    public RelayCommand ViewShipmentsCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            var result = await _service.GetShipmentsAsync(1, 100, null, null);
            Shipments.Clear();
            foreach (var item in result.Items) { Shipments.Add(item); }
            TodayCount = Shipments.Count(s => s.CreatedAtUtc.Date == DateTimeOffset.UtcNow.Date);
            InTransitCount = Shipments.Count(s => s.Status is "InTransit" or "PickedUp" or "OutForDelivery");
            DeliveredCount = Shipments.Count(s => s.Status == "Delivered");
            FailedCount = Shipments.Count(s => s.Status == "Failed");
            RaisePropertyChanged(nameof(TodayCount));
            RaisePropertyChanged(nameof(InTransitCount));
            RaisePropertyChanged(nameof(DeliveredCount));
            RaisePropertyChanged(nameof(FailedCount));
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await ReturnToLoginAsync(ex.Message); }
            else { Message = ex.Message; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        }
        finally { IsBusy = false; }
    }

    public static async Task ReturnToLoginAsync(string message)
    {
        await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage(message)));
    }
}
