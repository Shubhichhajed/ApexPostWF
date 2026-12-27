using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class ShipmentDetailsViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] public partial string TrackingNumber { get; set; } = string.Empty;
    [ObservableProperty] public partial ShipmentModel? Shipment { get; set; }
    [ObservableProperty] public partial ObservableCollection<ScanModel> Scans { get; set; } = [];
    [ObservableProperty] public partial ObservableCollection<IntakeRecord> Intakes { get; set; } = [];
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool CanRetry { get; set; }
    [ObservableProperty] public partial bool IsOverviewSelected { get; set; } = true;
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial string? ScannedValue { get; set; }

    public bool IsScansSelected => !IsOverviewSelected;

    partial void OnIsOverviewSelectedChanged(bool value) => OnPropertyChanged(nameof(IsScansSelected));

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("trackingNumber", out var value)) { TrackingNumber = Uri.UnescapeDataString(value.ToString() ?? string.Empty); }
        if (query.TryGetValue("scanResult", out value)) { ScannedValue = value.ToString(); }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(TrackingNumber)) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            Shipment = await App.DataService.GetShipmentAsync(TrackingNumber);
            Scans = new ObservableCollection<ScanModel>(await App.DataService.GetScansAsync(TrackingNumber));
            Intakes = new ObservableCollection<IntakeRecord>((await App.OperationsStore.GetIntakesAsync()).Where(item => item.TrackingNumber.Equals(TrackingNumber, StringComparison.OrdinalIgnoreCase)));
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired"))); }
            else { Message = ex.StatusCode == 404 ? "Shipment not found" : ex.Message; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task ShowOverviewAsync() { IsOverviewSelected = true; return Task.CompletedTask; }

    [RelayCommand]
    private Task ShowScansAsync() { IsOverviewSelected = false; return Task.CompletedTask; }

    [RelayCommand]
    private Task EditAsync() => Shell.Current.GoToAsync($"shipment-edit?trackingNumber={Uri.EscapeDataString(TrackingNumber)}");

    [RelayCommand]
    private Task ReceiveAtCounterAsync() => Shell.Current.GoToAsync($"intake?trackingNumber={Uri.EscapeDataString(TrackingNumber)}");

    [RelayCommand]
    private Task ShowLabelAsync() => Shell.Current.GoToAsync($"label?trackingNumber={Uri.EscapeDataString(TrackingNumber)}");
}
