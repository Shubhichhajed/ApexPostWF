using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class ShipmentDetailsViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private ShipmentModel _shipment;
    private bool _isBusy, _isOverviewSelected = true, _canRetry;
    private string _message = string.Empty;

    public ShipmentDetailsViewModel(IShipmentDataService service, ShipmentModel shipment)
    {
        _service = service;
        _shipment = shipment;
        Scans = new ObservableCollection<ScanModel>();
        LoadCommand = new AsyncRelayCommand(async _ => await LoadAsync());
        ShowOverviewCommand = new RelayCommand(_ => { IsOverviewSelected = true; });
        ShowScansCommand = new RelayCommand(_ => { IsOverviewSelected = false; });
        EditCommand = new RelayCommand(async _ => await Shell.Current.Navigation.PushAsync(new ShipmentEditPage(_service, Shipment)));
    }

    public ShipmentModel Shipment { get => _shipment; set => SetProperty(ref _shipment, value); }
    public ObservableCollection<ScanModel> Scans { get; }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public bool CanRetry { get => _canRetry; private set => SetProperty(ref _canRetry, value); }
    public bool IsOverviewSelected
    {
        get => _isOverviewSelected;
        set
        {
            if (SetProperty(ref _isOverviewSelected, value)) { RaisePropertyChanged(nameof(IsScansSelected)); }
        }
    }
    public bool IsScansSelected => !IsOverviewSelected;
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public AsyncRelayCommand LoadCommand { get; }
    public RelayCommand ShowOverviewCommand { get; }
    public RelayCommand ShowScansCommand { get; }
    public RelayCommand EditCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            Shipment = await _service.GetShipmentAsync(Shipment.TrackingNumber);
            Scans.Clear();
            foreach (var scan in await _service.GetScansAsync(Shipment.TrackingNumber)) { Scans.Add(scan); }
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await DashboardViewModel.ReturnToLoginAsync("Session expired"); }
            else
            {
                Message = ex.StatusCode == 404 ? "Shipment not found" : ex.Message;
                CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500;
            }
        }
        finally { IsBusy = false; }
    }
}
