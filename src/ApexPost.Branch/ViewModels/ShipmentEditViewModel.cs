using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class ShipmentEditViewModel : ObservableObject, IQueryAttributable
{
    private static readonly Regex TrackingPattern = new("^APX-[0-9]{8}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private ShipmentModel? _existing;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string TrackingNumber { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientName { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientPhone { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientAddress { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string RecipientCity { get; set; } = string.Empty;
    [ObservableProperty] public partial string Notes { get; set; } = string.Empty;
    [ObservableProperty] public partial double Weight { get; set; } = 1;
    [ObservableProperty] public partial string SelectedStatus { get; set; } = "Created";
    [ObservableProperty] public partial string SelectedBranch { get; set; } = "Central";
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool CanRetry { get; set; }
    [ObservableProperty] public partial bool RetryDelete { get; set; }
    [ObservableProperty] public partial Dictionary<string, string> ValidationErrors { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string[] StatusOptions { get; } = ["Created", "PickedUp", "InTransit", "OutForDelivery", "Delivered", "Failed"];
    public string[] BranchOptions { get; } = ["Central", "North", "South"];
    public bool IsEditing => _existing is not null;
    private bool CanSave => !IsBusy && !string.IsNullOrWhiteSpace(RecipientName) && !string.IsNullOrWhiteSpace(RecipientAddress)
        && !string.IsNullOrWhiteSpace(RecipientCity) && (_existing is not null || TrackingPattern.IsMatch(TrackingNumber));

    partial void OnIsBusyChanged(bool value) { SaveCommand.NotifyCanExecuteChanged(); DeleteCommand.NotifyCanExecuteChanged(); RetryCommand.NotifyCanExecuteChanged(); }
    partial void OnCanRetryChanged(bool value) => RetryCommand.NotifyCanExecuteChanged();
    partial void OnTrackingNumberChanged(string value) => ClearValidationError(nameof(TrackingNumber));
    partial void OnRecipientNameChanged(string value) => ClearValidationError(nameof(RecipientName));
    partial void OnRecipientPhoneChanged(string value) => ClearValidationError(nameof(RecipientPhone));
    partial void OnRecipientAddressChanged(string value) => ClearValidationError(nameof(RecipientAddress));
    partial void OnRecipientCityChanged(string value) => ClearValidationError(nameof(RecipientCity));
    partial void OnNotesChanged(string value) => ClearValidationError(nameof(Notes));
    partial void OnWeightChanged(double value) => ClearValidationError(nameof(Weight));
    partial void OnSelectedStatusChanged(string value) => ClearValidationError("Status");

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("trackingNumber", out var value)) { TrackingNumber = Uri.UnescapeDataString(value.ToString() ?? string.Empty); }
    }

    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
    private async Task SaveAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        RetryDelete = false;
        Message = string.Empty;
        ValidationErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var model = new ShipmentEditModel { TrackingNumber = TrackingNumber, Weight = Weight, RecipientName = RecipientName, RecipientPhone = RecipientPhone, RecipientAddress = RecipientAddress, RecipientCity = RecipientCity, Notes = Notes };
        try
        {
            if (_existing is null) { await App.DataService.CreateAsync(model); }
            else
            {
                await App.DataService.UpdateAsync(_existing.TrackingNumber, model);
                if (!string.Equals(SelectedStatus, _existing.Status, StringComparison.OrdinalIgnoreCase))
                {
                    await App.DataService.UpdateStatusAsync(_existing.TrackingNumber, SelectedStatus);
                }
            }
            await Shell.Current.GoToAsync("..");
        }
        catch (AppApiException ex)
        {
            if (ex.StatusCode == 401) { await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired"))); }
            else if (ex.StatusCode == 400)
            {
                var errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in ex.ValidationErrors) { errors[pair.Key.Split('.').Last().TrimStart('$')] = string.Join(" ", pair.Value); }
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
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        if (string.IsNullOrWhiteSpace(TrackingNumber) || IsBusy) { return; }
        IsBusy = true;
        try
        {
            _existing = await App.DataService.GetShipmentAsync(TrackingNumber);
            RecipientName = _existing.RecipientName;
            RecipientPhone = _existing.RecipientPhone;
            RecipientAddress = _existing.RecipientAddress;
            RecipientCity = _existing.RecipientCity;
            Weight = _existing.Weight;
            Notes = _existing.Notes ?? string.Empty;
            SelectedStatus = _existing.Status;
            OnPropertyChanged(nameof(IsEditing));
        }
        catch (AppApiException ex) { Message = ex.Message; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(IsEditing), AllowConcurrentExecutions = false)]
    private async Task DeleteAsync()
    {
        if (_existing is null || IsBusy) { return; }
        var confirmed = await Shell.Current.CurrentPage.DisplayAlertAsync("Delete shipment", $"Delete {_existing.TrackingNumber}?", "Delete", "Cancel");
        if (!confirmed) { return; }
        IsBusy = true;
        try { await App.DataService.DeleteAsync(_existing.TrackingNumber); await Shell.Current.GoToAsync("../..", true); }
        catch (AppApiException ex) { Message = ex.StatusCode == 403 ? "You don't have permission" : ex.Message; RetryDelete = true; CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500; }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanRetry), AllowConcurrentExecutions = false)]
    private async Task RetryAsync()
    {
        if (RetryDelete) { await DeleteAsync(); }
        else if (_existing is null) { await SaveAsync(); }
        else { await LoadAsync(); }
    }

    private void ClearValidationError(string field)
    {
        if (!ValidationErrors.ContainsKey(field)) { return; }
        var updated = new Dictionary<string, string>(ValidationErrors, StringComparer.OrdinalIgnoreCase);
        updated.Remove(field);
        ValidationErrors = updated;
    }
}
