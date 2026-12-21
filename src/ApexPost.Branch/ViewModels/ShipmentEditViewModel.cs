using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class ShipmentEditViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private readonly ShipmentModel? _existing;
    private string _trackingNumber = "", _recipientName = "", _recipientPhone = "", _recipientAddress = "", _recipientCity = "", _notes = "", _message = "";
    private double _weight = 1;
    private bool _isBusy;
    public ShipmentEditViewModel(IShipmentDataService service, ShipmentModel? existing = null)
    {
        _service = service; _existing = existing;
        if (existing != null) { TrackingNumber = existing.TrackingNumber; Weight = existing.Weight; RecipientName = existing.RecipientName; RecipientPhone = existing.RecipientPhone; RecipientAddress = existing.RecipientAddress; RecipientCity = existing.RecipientCity; Notes = existing.Notes ?? ""; }
        SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync(), _ => CanSave);
        DeleteCommand = new AsyncRelayCommand(async _ => await DeleteAsync(), _ => Existing != null && !IsBusy);
    }
    public ShipmentModel? Existing => _existing;
    public string TrackingNumber { get => _trackingNumber; set { SetProperty(ref _trackingNumber, value); RaiseSave(); } }
    public double Weight { get => _weight; set { SetProperty(ref _weight, value); RaiseSave(); } }
    public string RecipientName { get => _recipientName; set { SetProperty(ref _recipientName, value); RaiseSave(); } }
    public string RecipientPhone { get => _recipientPhone; set { SetProperty(ref _recipientPhone, value); RaiseSave(); } }
    public string RecipientAddress { get => _recipientAddress; set { SetProperty(ref _recipientAddress, value); RaiseSave(); } }
    public string RecipientCity { get => _recipientCity; set { SetProperty(ref _recipientCity, value); RaiseSave(); } }
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public bool IsBusy { get => _isBusy; set { SetProperty(ref _isBusy, value); SaveCommand.RaiseCanExecuteChanged(); DeleteCommand.RaiseCanExecuteChanged(); } }
    public Dictionary<string, string> ValidationErrors { get; } = new();
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    private bool CanSave => !IsBusy && !string.IsNullOrWhiteSpace(RecipientName) && !string.IsNullOrWhiteSpace(RecipientAddress) && !string.IsNullOrWhiteSpace(RecipientCity) && (Existing != null || System.Text.RegularExpressions.Regex.IsMatch(TrackingNumber, @"^APX-\\d{8}$"));
    private void RaiseSave() { SaveCommand.RaiseCanExecuteChanged(); }

    public async Task<bool> SaveAsync()
    {
        if (IsBusy) return false; IsBusy = true; Message = string.Empty; ValidationErrors.Clear(); RaisePropertyChanged(nameof(ValidationErrors));
        var model = new ShipmentEditModel { TrackingNumber = TrackingNumber, Weight = Weight, RecipientName = RecipientName, RecipientPhone = RecipientPhone, RecipientAddress = RecipientAddress, RecipientCity = RecipientCity, Notes = Notes };
        try
        {
            if (Existing == null) await _service.CreateAsync(model); else await _service.UpdateAsync(Existing.TrackingNumber, model);
            await Shell.Current.Navigation.PopAsync(); return true;
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) await DashboardViewModel.ReturnToLoginAsync("Session expired");
            else if (ex.StatusCode == 400)
            {
                foreach (var pair in ex.ValidationErrors) ValidationErrors[pair.Key] = string.Join(" ", pair.Value);
                Message = "Fix the highlighted fields"; RaisePropertyChanged(nameof(ValidationErrors));
            }
            else if (ex.StatusCode == 409) Message = ex.Message;
            else Message = ex.StatusCode == 403 ? "You don't have permission" : ex.StatusCode == 404 ? "Shipment not found" : ex.Message;
        }
        catch { Message = "Can't reach the server"; }
        finally { IsBusy = false; }
        return false;
    }

    public async Task<bool> DeleteAsync()
    {
        if (Existing == null || IsBusy) return false;
        var confirmed = await Application.Current!.Windows[0].Page!.DisplayAlertAsync("Delete shipment", $"Delete {Existing.TrackingNumber}?", "Delete", "Cancel");
        if (!confirmed) return false;
        IsBusy = true;
        try { await _service.DeleteAsync(Existing.TrackingNumber); await Shell.Current.Navigation.PopToRootAsync(); return true; }
        catch (AppApiException ex) { Message = ex.StatusCode == 403 ? "You don't have permission" : ex.StatusCode == 409 ? ex.Message : ex.StatusCode == 404 ? "Shipment not found" : ex.Message; }
        finally { IsBusy = false; }
        return false;
    }
}
