namespace ApexPost.Branch.Controls;

public partial class FloatingBottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty = BindableProperty.Create(nameof(ActiveRoute), typeof(string), typeof(FloatingBottomBar), "dashboard", propertyChanged: OnActiveRouteChanged);
    public FloatingBottomBar() => InitializeComponent();
    public string ActiveRoute { get => (string)GetValue(ActiveRouteProperty); set => SetValue(ActiveRouteProperty, value); }

    private static void OnActiveRouteChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var bar = (FloatingBottomBar)bindable; var route = newValue?.ToString();
        DashboardButtonTextColor(bar, route == "dashboard"); ShipmentsButtonTextColor(bar, route == "shipments"); SettingsButtonTextColor(bar, route == "settings");
    }
    private static void DashboardButtonTextColor(FloatingBottomBar bar, bool active) => bar.DashboardButton.TextColor = active ? (Color)Application.Current!.Resources["PrimaryColor"] : (Color)Application.Current!.Resources["MutedTextColor"];
    private static void ShipmentsButtonTextColor(FloatingBottomBar bar, bool active) => bar.ShipmentsButton.TextColor = active ? (Color)Application.Current!.Resources["PrimaryColor"] : (Color)Application.Current!.Resources["MutedTextColor"];
    private static void SettingsButtonTextColor(FloatingBottomBar bar, bool active) => bar.SettingsButton.TextColor = active ? (Color)Application.Current!.Resources["PrimaryColor"] : (Color)Application.Current!.Resources["MutedTextColor"];

    private async void ScanClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("scanner?purpose=find");

    private async void DashboardClicked(object? sender, EventArgs e)
    {
        if (ActiveRoute != "dashboard")
        {
            await Shell.Current.GoToAsync("//dashboard");
        }
        }
    private async void ShipmentsClicked(object? sender, EventArgs e) { if (ActiveRoute != "shipments") { await Shell.Current.GoToAsync("//shipments"); } }
    private async void SettingsClicked(object? sender, EventArgs e) { if (ActiveRoute != "settings") { await Shell.Current.GoToAsync("//settings"); } }
}
