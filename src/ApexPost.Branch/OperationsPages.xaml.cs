using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ZXing.Net.Maui;

namespace ApexPost.Branch;

public partial class ScannerPage : ContentPage
{
    public ScannerPage()
    {
        InitializeComponent();
        BindingContext = new ScannerViewModel();
        CameraReader.IsDetecting = false;
        CameraReader.IsVisible = App.DeviceFeatures.IsCameraSupported;
        CameraUnavailableLabel.IsVisible = !App.DeviceFeatures.IsCameraSupported;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!App.DeviceFeatures.IsCameraSupported) { return; }
        var granted = await App.DeviceFeatures.RequestScannerPermissionAsync(this);
        CameraReader.IsDetecting = granted;
        CameraUnavailableLabel.IsVisible = !granted;
        if (!granted) { CameraUnavailableLabel.Text = "Camera permission is unavailable. Use manual entry or enable it in app settings."; }
    }

    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var value = e.Results?.FirstOrDefault()?.Value;
        if (!string.IsNullOrWhiteSpace(value) && BindingContext is ScannerViewModel vm)
        {
            MainThread.BeginInvokeOnMainThread(async () => await vm.ProcessScanAsync(value));
        }
    }

    private void TorchClicked(object? sender, EventArgs e)
    {
        if (!App.DeviceFeatures.IsCameraSupported) { return; }
        CameraReader.IsTorchOn = !CameraReader.IsTorchOn;
        if (BindingContext is ScannerViewModel vm) { vm.TorchEnabled = CameraReader.IsTorchOn; }
    }
}

public partial class IntakePage : ContentPage
{
    public IntakePage() { InitializeComponent(); BindingContext = new IntakeViewModel(); }
    private async void ScanClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("scanner?purpose=intake");
}

public partial class DispatchBagPage : ContentPage
{
    public DispatchBagPage() { InitializeComponent(); BindingContext = new DispatchBagViewModel(); }
}

public partial class BagSummaryPage : ContentPage
{
    public BagSummaryPage() { InitializeComponent(); BindingContext = new BagSummaryViewModel(); }
    private async void DoneClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("../..");
}

public partial class ShipmentLabelPage : ContentPage
{
    public ShipmentLabelPage() { InitializeComponent(); BindingContext = new ShipmentLabelViewModel(); }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ShipmentLabelViewModel vm)
        {
            try { await vm.LoadCommand.ExecuteAsync(null); }
            catch (AppApiException ex) { await DisplayAlertAsync("Label unavailable", ex.Message, "OK"); }
        }
    }
}

public partial class CsvImportPage : ContentPage
{
    public CsvImportPage() { InitializeComponent(); BindingContext = new CsvImportViewModel(); }
}

public partial class BranchFinderPage : ContentPage
{
    public BranchFinderPage() { InitializeComponent(); BindingContext = new BranchFinderViewModel(); }
    private async void BranchSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (BindingContext is BranchFinderViewModel vm && e.CurrentSelection.FirstOrDefault() is ApexPost.Branch.Models.BranchLocation branch)
        {
            await vm.ShowDetailsCommand.ExecuteAsync(branch);
            if (sender is CollectionView collection) { collection.SelectedItem = null; }
        }
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is BranchFinderViewModel vm) { await vm.LoadCommand.ExecuteAsync(null); }
    }
}

public partial class DayReportPage : ContentPage
{
    public DayReportPage() { InitializeComponent(); BindingContext = new DayReportViewModel(); }
}
