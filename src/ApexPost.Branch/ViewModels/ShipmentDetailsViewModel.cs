using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class ShipmentDetailsViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private ShipmentModel _shipment;
    private bool _isBusy; private string _message = string.Empty;
    public ShipmentDetailsViewModel(IShipmentDataService service, ShipmentModel shipment) { _service = service; _shipment = shipment; Scans = new ObservableCollection<ScanModel>(); LoadCommand = new AsyncRelayCommand(async _ => await LoadAsync()); }
    public ShipmentModel Shipment { get => _shipment; set => SetProperty(ref _shipment, value); }
    public ObservableCollection<ScanModel> Scans { get; }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public AsyncRelayCommand LoadCommand { get; }

    public async Task LoadAsync()
    {
        IsBusy = true; Message = string.Empty;
        try
        {
            Shipment = await _service.GetShipmentAsync(Shipment.TrackingNumber);
            Scans.Clear(); foreach (var scan in await _service.GetScansAsync(Shipment.TrackingNumber)) { Scans.Add(scan); }
        }
        catch (AppApiException ex) { if (ex.StatusCode == 401) { await DashboardViewModel.ReturnToLoginAsync("Session expired"); } else { Message = ex.StatusCode == 404 ? "Shipment not found" : ex.Message; } }
        catch { Message = "Can't reach the server"; }
        finally { IsBusy = false; }
    }
}
