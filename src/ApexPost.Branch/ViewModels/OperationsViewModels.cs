using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Converters;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class ScannerViewModel : ObservableObject, IQueryAttributable
{
    [NotifyPropertyChangedFor(nameof(IsBagMode))]
    [ObservableProperty] public partial string Purpose { get; set; } = "find";
    [ObservableProperty] public partial string ManualTrackingNumber { get; set; } = string.Empty;
    [ObservableProperty] public partial string StatusMessage { get; set; } = "Point the camera at a shipment barcode";
    [ObservableProperty] public partial bool TorchEnabled { get; set; }
    [ObservableProperty] public partial bool IsProcessing { get; set; }
    [ObservableProperty] public partial int BagCount { get; set; }
    [ObservableProperty] public partial Color FeedbackColor { get; set; } = Color.FromArgb("#25824A");

    public bool CameraSupported => App.DeviceFeatures.IsCameraSupported;
    public bool IsBagMode => Purpose == "bag";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("purpose", out var value)) { Purpose = value.ToString() ?? "find"; }
        if (query.TryGetValue("bagCount", out value) && int.TryParse(value.ToString(), out var count)) { BagCount = count; }
    }

    [RelayCommand(CanExecute = nameof(CanManualScan), AllowConcurrentExecutions = false)]
    private Task ManualScanAsync() => ProcessScanAsync(ManualTrackingNumber);

    private bool CanManualScan => Regex.IsMatch(ManualTrackingNumber?.Trim() ?? string.Empty, "^APX-[0-9]{8}$", RegexOptions.CultureInvariant);

    partial void OnManualTrackingNumberChanged(string value) => ManualScanCommand.NotifyCanExecuteChanged();

    public async Task ProcessScanAsync(string? value)
    {
        var trackingNumber = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(trackingNumber) || IsProcessing) { return; }
        IsProcessing = true;
        try
        {
            StatusMessage = $"Scanned {trackingNumber}";
            if (Purpose is "bag" or "intake")
            {
                await Shell.Current.GoToAsync("..", new ShellNavigationQueryParameters { ["scanResult"] = trackingNumber });
                return;
            }

            try
            {
                await App.DataService.GetShipmentAsync(trackingNumber);
                FeedbackColor = Color.FromArgb("#25824A");
                StatusMessage = $"✓ Found {trackingNumber}";
                App.DeviceFeatures.ProvideScanFeedback(true);
                await Shell.Current.GoToAsync($"shipment-details?trackingNumber={Uri.EscapeDataString(trackingNumber)}");
            }
            catch (AppApiException ex) when (ex.StatusCode == 404)
            {
                FeedbackColor = Color.FromArgb("#B3261E");
                StatusMessage = $"⚠ Shipment not found: {trackingNumber}";
                App.DeviceFeatures.ProvideScanFeedback(false);
                var create = await App.UserInteraction.DisplayAlertAsync("Shipment not found", $"Create shipment {trackingNumber}?", "Create shipment", "Cancel");
                if (create) { await Shell.Current.GoToAsync($"shipment-edit?trackingNumber={Uri.EscapeDataString(trackingNumber)}"); }
            }
            catch (AppApiException ex) when (ex.StatusCode == 401)
            {
                await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired")));
            }
            catch (AppApiException ex) { StatusMessage = ex.Message; }
        }
        finally { IsProcessing = false; }
    }
}

public partial class IntakeViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] public partial string TrackingNumber { get; set; } = string.Empty;
    [ObservableProperty] public partial string Condition { get; set; } = "Good";
    [ObservableProperty] public partial string Notes { get; set; } = string.Empty;
    [ObservableProperty] public partial string? PhotoPath { get; set; }
    [ObservableProperty] public partial Location? ReceivedLocation { get; set; }
    [ObservableProperty] public partial string LocationText { get; set; } = "Location not recorded";
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBusy { get; set; }

    public string[] Conditions { get; } = ["Good", "Damaged", "Wet", "Opened"];
    public ImageSource? PhotoSource => string.IsNullOrWhiteSpace(PhotoPath) ? null : ImageSource.FromFile(PhotoPath);

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("trackingNumber", out var value)) { TrackingNumber = value.ToString() ?? string.Empty; }
        if (query.TryGetValue("scanResult", out value)) { TrackingNumber = value.ToString() ?? string.Empty; }
    }

    partial void OnPhotoPathChanged(string? value) => OnPropertyChanged(nameof(PhotoSource));

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task TakePhotoAsync()
    {
        try
        {
            var path = await App.DeviceFeatures.CapturePhotoAsync();
            if (path is not null)
            {
                if (PhotoPath is not null && File.Exists(PhotoPath)) { File.Delete(PhotoPath); }
                PhotoPath = path;
            }
        }
        catch (OperationCanceledException) { Message = "Photo capture was cancelled."; }
        catch (Exception ex) { Message = $"Photo could not be saved: {ex.Message}"; }
    }

    [RelayCommand]
    private void RemovePhoto()
    {
        if (PhotoPath is not null && File.Exists(PhotoPath)) { File.Delete(PhotoPath); }
        PhotoPath = null;
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task MarkReceivedHereAsync()
    {
        try
        {
            ReceivedLocation = await App.DeviceFeatures.GetCurrentLocationAsync();
            LocationText = ReceivedLocation is null ? "Location not recorded" : string.Format(CultureInfo.CurrentCulture,
                "{0:0.0000}° {1}, {2:0.0000}° {3} · ±{4:0} m · {5:t}", Math.Abs(ReceivedLocation.Latitude), ReceivedLocation.Latitude >= 0 ? "N" : "S",
                Math.Abs(ReceivedLocation.Longitude), ReceivedLocation.Longitude >= 0 ? "E" : "W", ReceivedLocation.Accuracy ?? 0, ReceivedLocation.Timestamp.LocalDateTime);
        }
        catch (OperationCanceledException) { Message = "Location request timed out. You can save the intake without GPS proof."; }
        catch (Exception ex) { Message = $"Location unavailable: {ex.Message}"; }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(TrackingNumber)) { Message = "Scan or enter a tracking number first."; return; }
        IsBusy = true;
        try
        {
            await App.OperationsStore.SaveIntakeAsync(new IntakeRecord
            {
                TrackingNumber = TrackingNumber,
                Condition = Condition,
                Notes = Notes,
                PhotoPath = PhotoPath,
                Latitude = ReceivedLocation?.Latitude,
                Longitude = ReceivedLocation?.Longitude,
                AccuracyMeters = ReceivedLocation?.Accuracy,
                ReceivedAt = DateTimeOffset.Now,
                LocationName = LocationText
            });
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Message = $"Intake could not be saved: {ex.Message}"; }
        finally { IsBusy = false; }
    }
}

public partial class DispatchBagViewModel : ObservableObject, IQueryAttributable
{
    private readonly HashSet<string> _trackingNumbers = new(StringComparer.OrdinalIgnoreCase);
    private readonly DateTimeOffset _startedAt = DateTimeOffset.Now;
    private bool _sessionExpired;
    [NotifyPropertyChangedFor(nameof(ItemCount), nameof(CountColor))]
    [ObservableProperty] public partial ObservableCollection<ShipmentModel> Items { get; set; } = [];
    [ObservableProperty] public partial ObservableCollection<DispatchBagGroup> Groups { get; set; } = [];
    [ObservableProperty] public partial int BagLimit { get; set; } = LoadBagLimit();
    [ObservableProperty] public partial string StatusMessage { get; set; } = "Scan shipments to add them to this dispatch bag.";
    [ObservableProperty] public partial Color FeedbackColor { get; set; } = Color.FromArgb("#25824A");
    [ObservableProperty] public partial bool IsBusy { get; set; }
    public int ItemCount => Items.Count;
    private static readonly BagCountToColorConverter BagCountColorConverter = new();
    public Color CountColor => (Color)BagCountColorConverter.Convert(ItemCount, typeof(Color), BagLimit, CultureInfo.CurrentCulture);

    private static int LoadBagLimit() => int.TryParse(Preferences.Get("ApexPost.BagLimit", "20"), out var limit) && limit is >= 1 and <= 100 ? limit : 20;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("scanResult", out var value)) { _ = HandleScanResultAsync(value.ToString()); }
    }

    private async Task HandleScanResultAsync(string? value)
    {
        await AddShipmentAsync(value);
        if (!_sessionExpired && Items.Count < BagLimit)
        {
            await Shell.Current.GoToAsync($"scanner?purpose=bag&bagCount={Items.Count}");
        }
    }

    [RelayCommand(CanExecute = nameof(CanScan), AllowConcurrentExecutions = false)]
    private Task ScanAsync() => Shell.Current.GoToAsync($"scanner?purpose=bag&bagCount={Items.Count}");

    private bool CanScan => !IsBusy && Items.Count < BagLimit;

    partial void OnIsBusyChanged(bool value) => ScanCommand.NotifyCanExecuteChanged();

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AddManualAsync(string? trackingNumber) => await AddShipmentAsync(trackingNumber);

    public async Task AddShipmentAsync(string? value)
    {
        var number = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(number)) { return; }
        if (_trackingNumbers.Contains(number)) { Reject($"Duplicate rejected: {number}"); return; }
        if (Items.Count >= BagLimit) { Reject($"Bag limit reached ({BagLimit})."); return; }
        IsBusy = true;
        try
        {
            var shipment = await App.DataService.GetShipmentAsync(number);
            _trackingNumbers.Add(number);
            Items.Add(shipment);
            Groups = [new DispatchBagGroup($"Scanned shipments ({Items.Count})", Items)];
            OnPropertyChanged(nameof(ItemCount));
            OnPropertyChanged(nameof(CountColor));
            ScanCommand.NotifyCanExecuteChanged();
            FeedbackColor = Color.FromArgb("#25824A");
            StatusMessage = Items.Count == BagLimit
                ? $"Bag full · {ItemCount} of {BagLimit} shipments added."
                : $"✓ Added {number} · {ItemCount} of {BagLimit}";
            App.DeviceFeatures.ProvideScanFeedback(true);
        }
        catch (AppApiException ex) when (ex.StatusCode == 404) { Reject($"Unknown shipment rejected: {number}"); }
        catch (AppApiException ex) when (ex.StatusCode == 401)
        {
            _sessionExpired = true;
            await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired")));
        }
        catch (AppApiException ex) { StatusMessage = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task CloseBagAsync()
    {
        if (Items.Count == 0) { StatusMessage = "Scan at least one shipment before closing the bag."; return; }
        var bag = new DispatchBag { StartedAt = _startedAt, Items = Items.ToList(), Limit = BagLimit, EndedAt = DateTimeOffset.Now };
        await Shell.Current.GoToAsync("bag-summary", new ShellNavigationQueryParameters { ["bag"] = bag });
    }

    private void Reject(string message)
    {
        FeedbackColor = Color.FromArgb("#B3261E");
        StatusMessage = $"⚠ {message}";
        App.DeviceFeatures.ProvideScanFeedback(false);
    }
}

public partial class BagSummaryViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] public partial DispatchBag? Bag { get; set; }
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("bag", out var value) && value is DispatchBag dispatchBag) { Bag = dispatchBag; }
    }
    public string StartedAtText => Bag?.StartedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? string.Empty;
    public string EndedAtText => Bag?.EndedAt?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? string.Empty;
    partial void OnBagChanged(DispatchBag? value) { OnPropertyChanged(nameof(StartedAtText)); OnPropertyChanged(nameof(EndedAtText)); }
}

public partial class ShipmentLabelViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] public partial ShipmentModel? Shipment { get; set; }
    [ObservableProperty] public partial string TrackingNumber { get; set; } = string.Empty;
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("trackingNumber", out var value)) { TrackingNumber = Uri.UnescapeDataString(value.ToString() ?? string.Empty); }
    }
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        if (string.IsNullOrWhiteSpace(TrackingNumber)) { return; }
        Shipment = await App.DataService.GetShipmentAsync(TrackingNumber);
    }
}

public partial class CsvImportViewModel : ObservableObject
{
    private const int MaximumRows = 100;
    [ObservableProperty] public partial ObservableCollection<CsvImportGroup> Groups { get; set; } = [];
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProgressText { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial int ImportedCount { get; set; }

    private bool CanImport => !IsBusy && Groups.SelectMany(group => group).Any(row => row.State == "Valid");

    partial void OnGroupsChanged(ObservableCollection<CsvImportGroup> value) => ImportCommand.NotifyCanExecuteChanged();

    partial void OnIsBusyChanged(bool value)
    {
        ImportCommand.NotifyCanExecuteChanged();
        CancelImportCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task PickCsvAsync()
    {
        try
        {
            var types = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.Android] = ["text/csv", "text/comma-separated-values"],
                [DevicePlatform.WinUI] = [".csv"]
            });
            var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Select shipment CSV", FileTypes = types });
            if (file is null) { return; }
            if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase)) { Message = "Choose a .csv file."; return; }
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            var text = await reader.ReadToEndAsync();
            ParseCsv(text);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Message = $"CSV could not be opened: {ex.Message}"; }
    }

    [RelayCommand(CanExecute = nameof(CanImport), AllowConcurrentExecutions = false)]
    private async Task ImportAsync(CancellationToken cancellationToken)
    {
        var candidates = Groups.SelectMany(group => group).Where(row => row.State == "Valid").ToList();
        if (candidates.Count == 0) { Message = "No valid rows to import."; return; }
        IsBusy = true;
        ImportedCount = 0;
        ProgressText = $"0 of {candidates.Count} imported";
        try
        {
            foreach (var row in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                row.State = "Importing";
                try
                {
                    await App.DataService.CreateAsync(new ShipmentEditModel
                    {
                        TrackingNumber = row.TrackingNumber,
                        Weight = row.Weight,
                        RecipientName = row.RecipientName,
                        RecipientPhone = row.RecipientPhone,
                        RecipientAddress = row.RecipientAddress,
                        RecipientCity = row.RecipientCity,
                        Notes = row.Notes
                    });
                    row.State = "Imported";
                    ImportedCount++;
                }
                catch (AppApiException ex)
                {
                    row.State = "Error";
                    row.Reason = ex.StatusCode == 409 ? $"409 conflict: {ex.Message}" : ex.StatusCode == 400 ? $"400 validation: {ex.Message}" : $"{ex.StatusCode}: {ex.Message}";
                    if (ex.StatusCode == 401) { await MainThread.InvokeOnMainThreadAsync(() => App.SetRootPage(new LoginPage("Session expired"))); break; }
                }
                ProgressText = $"{ImportedCount} of {candidates.Count} imported";
            }
            Message = "Import finished. Review each row for API errors.";
        }
        catch (OperationCanceledException) { Message = "Import cancelled. Completed rows are retained; unprocessed rows remain available."; }
        finally { IsBusy = false; RefreshGroups(); }
    }

    private void ParseCsv(string text)
    {
        var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var parsed = new List<CsvImportRow>();
        if (lines.Length < 2) { Message = "The CSV needs a header and at least one data row."; return; }
        var headers = ParseLine(lines[0]).Select(header => header.Trim()).ToArray();
        var required = new[] { "TrackingNumber", "Weight", "RecipientName", "RecipientPhone", "RecipientAddress", "RecipientCity" };
        var indices = required.ToDictionary(name => name, name => Array.FindIndex(headers, header => header.Equals(name, StringComparison.OrdinalIgnoreCase)));
        if (indices.Any(pair => pair.Value < 0))
        {
            Groups.Clear();
            ImportCommand.NotifyCanExecuteChanged();
            Message = "CSV headers must include: " + string.Join(", ", required);
            return;
        }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < lines.Length && parsed.Count < MaximumRows; i++)
        {
            var values = ParseLine(lines[i]);
            var row = new CsvImportRow { RowNumber = i + 1 };
            string Get(string key) => indices[key] < values.Count ? values[indices[key]].Trim() : string.Empty;
            row.TrackingNumber = Get("TrackingNumber").ToUpperInvariant();
            row.RecipientName = Get("RecipientName");
            row.RecipientPhone = Get("RecipientPhone");
            row.RecipientAddress = Get("RecipientAddress");
            row.RecipientCity = Get("RecipientCity");
            row.Notes = Array.FindIndex(headers, header => header.Equals("Notes", StringComparison.OrdinalIgnoreCase)) is var notesIndex && notesIndex >= 0 && notesIndex < values.Count ? values[notesIndex] : null;
            var weightText = Get("Weight");
            var errors = new List<string>();
            if (!Regex.IsMatch(row.TrackingNumber, "^APX-[0-9]{8}$", RegexOptions.CultureInvariant)) { errors.Add("Tracking number must be APX- followed by 8 digits"); }
            else if (!seen.Add(row.TrackingNumber)) { errors.Add("Duplicate tracking number in this file"); }
            if (!double.TryParse(weightText, NumberStyles.Float, CultureInfo.InvariantCulture, out var weight) || weight <= 0) { errors.Add("Weight must be a positive number"); }
            else { row.Weight = weight; }
            if (string.IsNullOrWhiteSpace(row.RecipientName)) { errors.Add("Recipient name is required"); }
            if (string.IsNullOrWhiteSpace(row.RecipientAddress)) { errors.Add("Recipient address is required"); }
            if (string.IsNullOrWhiteSpace(row.RecipientCity)) { errors.Add("Recipient city is required"); }
            row.State = errors.Count == 0 ? "Valid" : "Invalid";
            row.Reason = errors.Count == 0 ? null : string.Join("; ", errors);
            parsed.Add(row);
        }
        Groups.Clear();
        Groups.Add(new CsvImportGroup("Valid", parsed.Where(row => row.State == "Valid")));
        Groups.Add(new CsvImportGroup("Invalid", parsed.Where(row => row.State == "Invalid")));
        ImportCommand.NotifyCanExecuteChanged();
        Message = lines.Length - 1 > MaximumRows ? $"Preview limited to {MaximumRows} rows." : $"Loaded {parsed.Count} rows. Invalid rows are skipped; import continues after API errors.";
    }

    private void RefreshGroups()
    {
        var rows = Groups.SelectMany(group => group).ToList();
        Groups = new ObservableCollection<CsvImportGroup>
        {
            new("Valid and imported", rows.Where(row => row.State is "Valid" or "Imported")),
            new("Invalid and API errors", rows.Where(row => row.State is "Invalid" or "Error"))
        };
        ImportCommand.NotifyCanExecuteChanged();
    }

    private static List<string> ParseLine(string line)
    {
        var result = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
            else if (line[i] == '"') { quoted = !quoted; }
            else if (line[i] == ',' && !quoted) { result.Add(cell.ToString()); cell.Clear(); }
            else { cell.Append(line[i]); }
        }
        result.Add(cell.ToString());
        return result;
    }

    [RelayCommand(CanExecute = nameof(IsBusy))]
    private void CancelImport() => ImportCommand.Cancel();
}

public partial class BranchFinderViewModel : ObservableObject
{
    [ObservableProperty] public partial ObservableCollection<BranchLocation> Branches { get; set; } = [];
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBusy { get; set; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        IsBusy = true;
        IReadOnlyList<BranchLocation> locations = [];
        try
        {
            locations = await App.BranchCatalog.GetBranchesAsync();
            if (DeviceInfo.Platform != DevicePlatform.Android)
            {
                Branches = new ObservableCollection<BranchLocation>(locations);
                Message = "Location is not available on this device. Showing branches without distance.";
                return;
            }
            var current = await App.DeviceFeatures.GetCurrentLocationAsync();
            if (current is null)
            {
                Branches = new ObservableCollection<BranchLocation>(locations);
                Message = "Current location unavailable. Showing the branch directory.";
                return;
            }
            foreach (var branch in locations)
            {
                branch.DistanceMeters = Location.CalculateDistance(current, new Location(branch.Latitude, branch.Longitude), DistanceUnits.Kilometers) * 1000;
            }
            Branches = new ObservableCollection<BranchLocation>(locations.OrderBy(branch => branch.DistanceMeters));
            Message = "Sorted by distance from your current location.";
        }
        catch (OperationCanceledException)
        {
            Branches = new ObservableCollection<BranchLocation>(locations);
            Message = "Location request timed out. Showing the branch directory without distances.";
        }
        catch (Exception ex) { Message = $"Branch list could not be loaded: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task ShowDetailsAsync(BranchLocation? branch)
    {
        if (branch is null) { return Task.CompletedTask; }
        return App.UserInteraction.DisplayAlertAsync(branch.Name, $"{branch.City}\n{branch.Address}\n{(branch.DistanceMeters is null ? "Distance unavailable" : $"{branch.DistanceMeters:0} m")}", "Close");
    }
}

public partial class DayReportViewModel : ObservableObject
{
    [ObservableProperty] public partial DailyReport Report { get; set; } = new();
    [ObservableProperty] public partial string Message { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBusy { get; set; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try { Report = new DailyReport { Records = (await App.OperationsStore.GetIntakesForDayAsync(DateOnly.FromDateTime(DateTime.Today))).ToList() }; }
        catch (Exception ex) { Message = $"Report could not be loaded: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task ExportAsync(CancellationToken cancellationToken)
    {
        try
        {
            var csv = new StringBuilder("Time,TrackingNumber,Condition,Latitude,Longitude,Photo\r\n");
            foreach (var record in Report.Records)
            {
                csv.Append(Csv(record.ReceivedAt.ToLocalTime().ToString("o", CultureInfo.InvariantCulture))).Append(',')
                    .Append(Csv(record.TrackingNumber)).Append(',').Append(Csv(record.Condition)).Append(',')
                    .Append(record.Latitude?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append(',')
                    .Append(record.Longitude?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append(',')
                    .Append(record.HasPhoto ? "Yes" : "No").Append("\r\n");
            }
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv.ToString()));
            var result = await App.DeviceFeatures.SaveFileAsync($"apexpost-day-report-{Report.Date:yyyy-MM-dd}.csv", stream, cancellationToken);
            Message = result.IsSuccessful ? $"Report saved: {result.FilePath}" : $"Report not saved: {result.Exception?.Message ?? "cancelled"}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Message = $"Report export failed: {ex.Message}"; }
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
