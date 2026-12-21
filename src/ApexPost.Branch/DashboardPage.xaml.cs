using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class DashboardPage : ContentPage
{
    public DashboardPage()
    {
        InitializeComponent();
        BindingContext = new DashboardViewModel(App.DataService);
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is DashboardViewModel vm) { await vm.LoadAsync(); }
    }
    private async void NewShipmentClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//new-shipment");
}
