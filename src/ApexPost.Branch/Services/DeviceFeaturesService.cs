using CommunityToolkit.Maui.Storage;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed class DeviceFeaturesService
{
    public bool IsCameraSupported => DeviceInfo.Platform == DevicePlatform.Android && ZXing.Net.Maui.BarcodeScanning.IsSupported;
    public bool IsLocationSupported => DeviceInfo.Platform == DevicePlatform.Android;

    public async Task<bool> RequestScannerPermissionAsync(Page page)
    {
        if (!IsCameraSupported) { return false; }
        return await EnsurePermissionAsync<Permissions.Camera>(page, "Camera access is used only while scanning a shipment.");
    }

    public async Task<string?> CapturePhotoAsync(Page page, CancellationToken cancellationToken = default)
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
        {
            await page.DisplayAlertAsync("Camera unavailable", "Parcel photos are available on Android. This device can continue without a photo.", "OK");
            return null;
        }

        if (!await EnsurePermissionAsync<Permissions.Camera>(page, "Camera access is needed only when you take a parcel photo.")) { return null; }
        var photo = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions { Title = "Parcel condition" });
        if (photo is null) { return null; }

        var directory = Path.Combine(FileSystem.AppDataDirectory, "intake-photos");
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, $"{Guid.NewGuid():N}{Path.GetExtension(photo.FileName)}");
        await using var input = await photo.OpenReadAsync();
        await using var output = File.Create(destination);
        await input.CopyToAsync(output, cancellationToken);
        return destination;
    }

    public async Task<Location?> GetCurrentLocationAsync(Page page, GeolocationAccuracy accuracy = GeolocationAccuracy.Medium, CancellationToken cancellationToken = default)
    {
        if (!IsLocationSupported)
        {
            await page.DisplayAlertAsync("Location unavailable", "GPS proof is available on Android. You can still record the intake on this device.", "OK");
            return null;
        }

        if (!await EnsurePermissionAsync<Permissions.LocationWhenInUse>(page, "Location is requested only when you mark a parcel received at this counter.")) { return null; }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        return await Geolocation.Default.GetLocationAsync(new GeolocationRequest(accuracy, TimeSpan.FromSeconds(12)), timeout.Token);
    }

    public async Task<FileSaverResult> SaveFileAsync(string fileName, Stream contents, CancellationToken cancellationToken = default) =>
        await FileSaver.Default.SaveAsync(fileName, contents, cancellationToken);

    public void ProvideScanFeedback(bool accepted)
    {
        if (DeviceInfo.Platform == DevicePlatform.Android && Vibration.Default.IsSupported)
        {
            Vibration.Default.Vibrate(accepted ? TimeSpan.FromMilliseconds(70) : TimeSpan.FromMilliseconds(180));
        }
    }

    private static async Task<bool> EnsurePermissionAsync<TPermission>(Page page, string explanation)
        where TPermission : Permissions.BasePermission, new()
    {
        var status = await Permissions.CheckStatusAsync<TPermission>();
        if (status == PermissionStatus.Granted) { return true; }

        var proceed = await page.DisplayAlertAsync("Permission needed", explanation, "Continue", "Not now");
        if (!proceed) { return false; }

        status = await Permissions.RequestAsync<TPermission>();
        if (status == PermissionStatus.Granted) { return true; }

        var openSettings = await page.DisplayAlertAsync("Permission denied", "You can enable this permission in app settings. The operation can continue without this device feature.", "Open settings", "Cancel");
        if (openSettings) { AppInfo.ShowSettingsUI(); }
        return false;
    }
}
