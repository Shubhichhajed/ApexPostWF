using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private string bagLimitMessage = string.Empty;

    [ObservableProperty]
    public partial string ThemeMode { get; set; } = ThemeManager.CurrentMode;
    [ObservableProperty]
    public partial string BagLimitText { get; set; } = Preferences.Get("ApexPost.BagLimit", "20");

    public string BagLimitMessage
    {
        get => bagLimitMessage;
        private set => SetProperty(ref bagLimitMessage, value);
    }

    public string DisplayName => App.DataService.DisplayName ?? "Staff";
    public string ApiAddress => App.DataService.ApiAddress.ToString();
    public string[] ThemeOptions { get; } = ["System", "Light", "Dark"];

    partial void OnThemeModeChanged(string value) => ThemeManager.SetMode(value);

    partial void OnBagLimitTextChanged(string value)
    {
        if (int.TryParse(value, out var limit) && limit is >= 1 and <= 100)
        {
            Preferences.Set("ApexPost.BagLimit", value);
            BagLimitMessage = string.Empty;
        }
        else { BagLimitMessage = "Enter a whole number from 1 to 100."; }
    }

    [RelayCommand]
    private void SignOut()
    {
        App.DataService.SignOut();
        App.SetRootPage(new LoginPage());
    }

    [RelayCommand]
    private Task ImportCsvAsync() => Shell.Current.GoToAsync("csv-import");

    [RelayCommand]
    private Task FindBranchAsync() => Shell.Current.GoToAsync("branch-finder");

    [RelayCommand]
    private Task DayReportAsync() => Shell.Current.GoToAsync("day-report");

    [RelayCommand]
    private Task DispatchBagAsync() => Shell.Current.GoToAsync("dispatch-bag");
}
