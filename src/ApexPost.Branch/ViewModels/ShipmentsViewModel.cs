using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class ShipmentsViewModel : ObservableObject
{
    private int _page = 1;

    [ObservableProperty] public partial ObservableCollection<ShipmentModel> Shipments { get; set; } = [];
    [ObservableProperty] public partial string Search { get; set; } = string.Empty;
    [ObservableProperty] public partial string Status { get; set; } = string.Empty;
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool CanRetry { get; set; }
    [ObservableProperty] public partial bool HasNext { get; set; }
    [ObservableProperty] public partial bool HasPrevious { get; set; }
    [ObservableProperty] public partial ShipmentModel? SelectedShipment { get; set; }

    public string[] StatusFilters { get; } = ["All", "Created", "PickedUp", "InTransit", "OutForDelivery", "Delivered", "Failed"];

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            var result = await App.DataService.GetShipmentsAsync(_page, 10, string.IsNullOrEmpty(Status) ? null : Status, string.IsNullOrEmpty(Search) ? null : Search);
            Shipments = new ObservableCollection<ShipmentModel>(result.Items);
            HasNext = result.HasNextPage;
            HasPrevious = result.HasPreviousPage;
            if (Shipments.Count == 0) { Message = "No shipments found"; }
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired"))); }
            else { Message = ex.Message; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task FilterStatusAsync(string? selected)
    {
        Status = selected is null or "All" ? string.Empty : selected;
        _page = 1;
        await LoadAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task OpenSelectedShipmentAsync()
    {
        if (SelectedShipment is null) { return; }
        var number = Uri.EscapeDataString(SelectedShipment.TrackingNumber);
        await Shell.Current.GoToAsync($"shipment-details?trackingNumber={number}");
        SelectedShipment = null;
    }

    [RelayCommand]
    private Task NewShipmentAsync() => Shell.Current.GoToAsync("//new-shipment");

    [RelayCommand(CanExecute = nameof(HasPrevious), AllowConcurrentExecutions = false)]
    private async Task PreviousAsync() { _page = Math.Max(1, _page - 1); await LoadAsync(); }

    [RelayCommand(CanExecute = nameof(HasNext), AllowConcurrentExecutions = false)]
    private async Task NextAsync() { _page++; await LoadAsync(); }

    [RelayCommand]
    private Task ScanAsync() => Shell.Current.GoToAsync("scanner?purpose=find");
}
