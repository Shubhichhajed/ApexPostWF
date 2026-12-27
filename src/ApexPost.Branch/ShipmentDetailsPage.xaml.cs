using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentDetailsPage : ContentPage
{
    public ShipmentDetailsPage()
    {
        InitializeComponent();
        BindingContext = new ShipmentDetailsViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ShipmentDetailsViewModel vm) { await vm.LoadCommand.ExecuteAsync(null); }
    }
}
