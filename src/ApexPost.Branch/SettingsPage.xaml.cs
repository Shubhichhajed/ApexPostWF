using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
        BindingContext = new SettingsViewModel(App.DataService);
    }
}
