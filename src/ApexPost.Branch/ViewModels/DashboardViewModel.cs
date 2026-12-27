using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    [ObservableProperty] public partial ObservableCollection<ShipmentModel> Shipments { get; set; } = [];
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool CanRetry { get; set; }
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial int TodayCount { get; set; }
    [ObservableProperty] public partial int InTransitCount { get; set; }
    [ObservableProperty] public partial int DeliveredCount { get; set; }
    [ObservableProperty] public partial int FailedCount { get; set; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            var result = await App.DataService.GetShipmentsAsync(1, 50, null, null);
            Shipments = new ObservableCollection<ShipmentModel>(result.Items);
            TodayCount = Shipments.Count(item => item.CreatedAtUtc.Date == DateTimeOffset.UtcNow.Date);
            InTransitCount = Shipments.Count(item => item.Status is "InTransit" or "PickedUp" or "OutForDelivery");
            DeliveredCount = Shipments.Count(item => item.Status == "Delivered");
            FailedCount = Shipments.Count(item => item.Status == "Failed");
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired"))); }
            else { Message = ex.Message; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task NewShipmentAsync() => Shell.Current.GoToAsync("//new-shipment");

    [RelayCommand]
    private Task ViewShipmentsAsync() => Shell.Current.GoToAsync("//shipments");
}
