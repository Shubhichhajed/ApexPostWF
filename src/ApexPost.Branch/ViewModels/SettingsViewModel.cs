using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class SettingsViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private bool _isDark;
    public SettingsViewModel(IShipmentDataService service) { _service = service; SignOutCommand = new RelayCommand(_ => SignOut()); }
    public string DisplayName => _service.DisplayName ?? "Staff";
    public string ApiAddress => _service.ApiAddress.ToString();
    public bool IsDark { get => _isDark; set { if (SetProperty(ref _isDark, value))
        {
            Application.Current!.UserAppTheme = value ? AppTheme.Dark : AppTheme.Light;
            Application.Current.Resources["PageBackgroundColor"] = value ? Color.FromArgb("#121212") : Color.FromArgb("#F5F5F8");
            Application.Current.Resources["SurfaceColor"] = value ? Color.FromArgb("#1E1E1E") : Colors.White;
            Application.Current.Resources["TextColor"] = value ? Colors.White : Color.FromArgb("#202124");
            Application.Current.Resources["MutedTextColor"] = value ? Color.FromArgb("#BBBBBB") : Color.FromArgb("#777777");
        } } }
    public RelayCommand SignOutCommand { get; }
    private void SignOut() { _service.SignOut(); App.SetRootPage(new LoginPage()); }
}
