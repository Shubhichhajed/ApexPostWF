using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class DashboardPage : ContentPage
{
    public DashboardPage()
    {
        InitializeComponent();
        BindingContext = new DashboardViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is DashboardViewModel vm) { await vm.LoadCommand.ExecuteAsync(null); }
    }
}
