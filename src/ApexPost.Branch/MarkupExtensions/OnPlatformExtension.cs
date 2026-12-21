using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;

namespace ApexPost.Branch.MarkupExtensions;

[ContentProperty(nameof(Default))]
public sealed class OnPlatformExtension : IMarkupExtension<double>
{
    public double Android { get; set; } = double.NaN;
    public double WinUI { get; set; } = double.NaN;
    public double Default { get; set; } = double.NaN;

    public double ProvideValue(IServiceProvider serviceProvider)
    {
        var value = DeviceInfo.Platform switch
        {
            var platform when platform == DevicePlatform.Android => Android,
            var platform when platform == DevicePlatform.WinUI => WinUI,
            _ => double.NaN
        };

        value = double.IsNaN(value) ? Default : value;
        return double.IsNaN(value)
            ? throw new InvalidOperationException("Provide a value for the current platform or Default.")
            : value;
    }

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
