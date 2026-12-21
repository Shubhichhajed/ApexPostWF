using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentDetailsPage : ContentPage
{
    public ShipmentDetailsPage(IShipmentDataService service, ShipmentModel shipment)
    {
        InitializeComponent();
        BindingContext = new ShipmentDetailsViewModel(service, shipment);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ShipmentDetailsViewModel vm) { await vm.LoadAsync(); }
    }
}
