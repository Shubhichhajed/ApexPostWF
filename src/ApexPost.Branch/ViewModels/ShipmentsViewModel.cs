using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class ShipmentsViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private string _search = string.Empty, _status = string.Empty, _message = string.Empty;
    private bool _isBusy, _canRetry;
    private int _page = 1;
    private bool _hasNext, _hasPrevious;

    public ShipmentsViewModel(IShipmentDataService service)
    {
        _service = service;
        Shipments = new ObservableCollection<ShipmentModel>();
        StatusFilters = new[] { "All", "Created", "PickedUp", "InTransit", "OutForDelivery", "Delivered", "Failed" };
        LoadCommand = new AsyncRelayCommand(async _ => await LoadAsync());
        FilterCommand = new AsyncRelayCommand(async value =>
        {
            Status = value?.ToString() == "All" ? string.Empty : value?.ToString() ?? string.Empty;
            _page = 1;
            await LoadAsync();
        });
        NewShipmentCommand = new RelayCommand(async _ => await Shell.Current.GoToAsync("//new-shipment"));
        NextCommand = new AsyncRelayCommand(async _ => { _page++; await LoadAsync(); }, _ => HasNext && !IsBusy);
        PreviousCommand = new AsyncRelayCommand(async _ => { _page--; await LoadAsync(); }, _ => HasPrevious && !IsBusy);
        OpenCommand = new RelayCommand(async parameter =>
        {
            if (parameter is ShipmentModel shipment) { await Shell.Current.Navigation.PushAsync(new ShipmentDetailsPage(_service, shipment)); }
        });
    }

    public ObservableCollection<ShipmentModel> Shipments { get; }
    public string[] StatusFilters { get; }
    public string Search { get => _search; set { SetProperty(ref _search, value); _page = 1; } }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public bool IsBusy { get => _isBusy; set { SetProperty(ref _isBusy, value); NextCommand.RaiseCanExecuteChanged(); PreviousCommand.RaiseCanExecuteChanged(); } }
    public bool CanRetry { get => _canRetry; private set => SetProperty(ref _canRetry, value); }
    public bool HasNext { get => _hasNext; set { SetProperty(ref _hasNext, value); NextCommand.RaiseCanExecuteChanged(); } }
    public bool HasPrevious { get => _hasPrevious; set { SetProperty(ref _hasPrevious, value); PreviousCommand.RaiseCanExecuteChanged(); } }
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand FilterCommand { get; }
    public AsyncRelayCommand NextCommand { get; }
    public AsyncRelayCommand PreviousCommand { get; }
    public RelayCommand NewShipmentCommand { get; }
    public RelayCommand OpenCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            var result = await _service.GetShipmentsAsync(_page, 10, string.IsNullOrEmpty(Status) ? null : Status, string.IsNullOrEmpty(Search) ? null : Search);
            Shipments.Clear();
            foreach (var item in result.Items) { Shipments.Add(item); }
            HasNext = result.HasNextPage;
            HasPrevious = result.HasPreviousPage;
            if (Shipments.Count == 0) { Message = "No shipments found"; }
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await DashboardViewModel.ReturnToLoginAsync("Session expired"); }
            else { Message = ex.Message; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        }
        finally { IsBusy = false; }
    }
}
