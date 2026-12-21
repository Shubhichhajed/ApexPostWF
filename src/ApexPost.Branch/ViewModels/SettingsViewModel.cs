using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class SettingsViewModel : ObservableObject
{
    private const string ThemePreference = "ApexPost.Theme";
    private readonly IShipmentDataService _service;
    private bool _isDark;

    public SettingsViewModel(IShipmentDataService service)
    {
        _service = service;
        _isDark = Preferences.Get(ThemePreference, "light") == "dark";
        ApplySavedTheme();
        SignOutCommand = new RelayCommand(_ => SignOut());
    }

    public string DisplayName => _service.DisplayName ?? "Staff";
    public string ApiAddress => _service.ApiAddress.ToString();
    public bool IsDark
    {
        get => _isDark;
        set
        {
            if (SetProperty(ref _isDark, value))
            {
                Preferences.Set(ThemePreference, value ? "dark" : "light");
                ApplyTheme(value);
            }
        }
    }

    public static void ApplySavedTheme() =>
        ApplyTheme(Preferences.Get(ThemePreference, "light") == "dark");

    private static void ApplyTheme(bool isDark)
    {
        Application.Current!.UserAppTheme = isDark ? AppTheme.Dark : AppTheme.Light;
        Application.Current.Resources["PageBackgroundColor"] = isDark ? Color.FromArgb("#121212") : Color.FromArgb("#F5F5F8");
        Application.Current.Resources["SurfaceColor"] = isDark ? Color.FromArgb("#1E1E1E") : Colors.White;
        Application.Current.Resources["TextColor"] = isDark ? Colors.White : Color.FromArgb("#202124");
        Application.Current.Resources["MutedTextColor"] = isDark ? Color.FromArgb("#BBBBBB") : Color.FromArgb("#777777");
    }

    public RelayCommand SignOutCommand { get; }
    private void SignOut() { _service.SignOut(); App.SetRootPage(new LoginPage()); }
}
