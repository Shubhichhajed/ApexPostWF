using ApexPost.Branch.Models;
using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class ShipmentEditViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private readonly ShipmentModel? _existing;
    private string _trackingNumber = "", _recipientName = "", _recipientPhone = "", _recipientAddress = "", _recipientCity = "", _notes = "", _message = "";
    private string _selectedStatus = "Created", _selectedBranch = "Central";
    private double _weight = 1;
    private bool _isBusy, _canRetry, _retryDelete;
    private Dictionary<string, string> _validationErrors = new(StringComparer.OrdinalIgnoreCase);

    public ShipmentEditViewModel(IShipmentDataService service, ShipmentModel? existing = null)
    {
        _service = service;
        _existing = existing;
        StatusOptions = ["Created", "PickedUp", "InTransit", "OutForDelivery", "Delivered", "Failed"];
        BranchOptions = ["Central", "North", "South"];
        if (existing != null)
        {
            _trackingNumber = existing.TrackingNumber;
            _weight = existing.Weight;
            _recipientName = existing.RecipientName;
            _recipientPhone = existing.RecipientPhone;
            _recipientAddress = existing.RecipientAddress;
            _recipientCity = existing.RecipientCity;
            _notes = existing.Notes ?? string.Empty;
            _selectedStatus = existing.Status;
        }
        SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync(), _ => CanSave);
        DeleteCommand = new AsyncRelayCommand(async _ => await DeleteAsync(), _ => Existing != null && !IsBusy);
        RetryCommand = new AsyncRelayCommand(async _ => await RetryAsync(), _ => CanRetry && !IsBusy);
    }

    public ShipmentModel? Existing => _existing;
    public bool IsEditing => Existing != null;
    public string[] StatusOptions { get; }
    public string[] BranchOptions { get; }
    public string TrackingNumber { get => _trackingNumber; set { SetProperty(ref _trackingNumber, value); ClearValidationError(nameof(TrackingNumber)); RaiseSave(); } }
    public double Weight { get => _weight; set { SetProperty(ref _weight, value); ClearValidationError(nameof(Weight)); RaiseSave(); } }
    public string RecipientName { get => _recipientName; set { SetProperty(ref _recipientName, value); ClearValidationError(nameof(RecipientName)); RaiseSave(); } }
    public string RecipientPhone { get => _recipientPhone; set { SetProperty(ref _recipientPhone, value); ClearValidationError(nameof(RecipientPhone)); RaiseSave(); } }
    public string RecipientAddress { get => _recipientAddress; set { SetProperty(ref _recipientAddress, value); ClearValidationError(nameof(RecipientAddress)); RaiseSave(); } }
    public string RecipientCity { get => _recipientCity; set { SetProperty(ref _recipientCity, value); ClearValidationError(nameof(RecipientCity)); RaiseSave(); } }
    public string Notes { get => _notes; set { SetProperty(ref _notes, value); ClearValidationError(nameof(Notes)); } }
    public string SelectedStatus { get => _selectedStatus; set { SetProperty(ref _selectedStatus, value); ClearValidationError("Status"); } }
    public string SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public bool IsBusy { get => _isBusy; set { SetProperty(ref _isBusy, value); SaveCommand.RaiseCanExecuteChanged(); DeleteCommand.RaiseCanExecuteChanged(); RetryCommand.RaiseCanExecuteChanged(); } }
    public bool CanRetry { get => _canRetry; private set { if (SetProperty(ref _canRetry, value)) { RetryCommand.RaiseCanExecuteChanged(); } } }
    public Dictionary<string, string> ValidationErrors
    {
        get => _validationErrors;
        private set => SetProperty(ref _validationErrors, value);
    }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand RetryCommand { get; }
    private bool CanSave => !IsBusy && !string.IsNullOrWhiteSpace(RecipientName) && !string.IsNullOrWhiteSpace(RecipientAddress) && !string.IsNullOrWhiteSpace(RecipientCity) && (Existing != null || System.Text.RegularExpressions.Regex.IsMatch(TrackingNumber, @"^APX-\d{8}$"));
    private void RaiseSave() => SaveCommand.RaiseCanExecuteChanged();

    public async Task<bool> SaveAsync()
    {
        if (IsBusy) { return false; }
        IsBusy = true;
        CanRetry = false;
        _retryDelete = false;
        Message = string.Empty;
        ValidationErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var model = new ShipmentEditModel { TrackingNumber = TrackingNumber, Weight = Weight, RecipientName = RecipientName, RecipientPhone = RecipientPhone, RecipientAddress = RecipientAddress, RecipientCity = RecipientCity, Notes = Notes };
        try
        {
            if (Existing == null) { await _service.CreateAsync(model); }
            else
            {
                await _service.UpdateAsync(Existing.TrackingNumber, model);
                if (!string.Equals(SelectedStatus, Existing.Status, StringComparison.OrdinalIgnoreCase))
                {
                    await _service.UpdateStatusAsync(Existing.TrackingNumber, SelectedStatus);
                }
            }
            await Shell.Current.Navigation.PopAsync();
            return true;
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await DashboardViewModel.ReturnToLoginAsync("Session expired"); }
            else if (ex.StatusCode == 400)
            {
                var errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in ex.ValidationErrors)
                {
                    var field = pair.Key.Split('.').Last().TrimStart('$');
                    errors[field] = string.Join(" ", pair.Value);
                }
                ValidationErrors = errors;
                Message = "Fix the highlighted fields";
            }
            else
            {
                Message = ex.StatusCode == 409 ? ex.Message : ex.StatusCode == 403 ? "You don't have permission" : ex.StatusCode == 404 ? "Shipment not found" : ex.Message;
                CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500;
            }
        }
        finally { IsBusy = false; }
        return false;
    }

    public async Task<bool> DeleteAsync()
    {
        if (Existing == null || IsBusy) { return false; }
        CanRetry = false;
        var confirmed = await Application.Current!.Windows[0].Page!.DisplayAlertAsync("Delete shipment", $"Delete {Existing.TrackingNumber}?", "Delete", "Cancel");
        if (!confirmed) { return false; }
        IsBusy = true;
        try { await _service.DeleteAsync(Existing.TrackingNumber); await Shell.Current.Navigation.PopToRootAsync(); return true; }
        catch (AppApiException ex)
        {
            Message = ex.StatusCode == 403 ? "You don't have permission" : ex.StatusCode == 409 ? ex.Message : ex.StatusCode == 404 ? "Shipment not found" : ex.Message;
            _retryDelete = true;
            CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500;
        }
        finally { IsBusy = false; }
        return false;
    }

    private async Task RetryAsync()
    {
        if (_retryDelete) { await DeleteAsync(); }
        else { await SaveAsync(); }
    }

    private void ClearValidationError(string field)
    {
        if (!ValidationErrors.ContainsKey(field)) { return; }
        var updated = new Dictionary<string, string>(ValidationErrors, StringComparer.OrdinalIgnoreCase);
        updated.Remove(field);
        ValidationErrors = updated;
    }
}
