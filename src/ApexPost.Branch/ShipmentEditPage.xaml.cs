using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentEditPage : ContentPage
{
    public ShipmentEditPage(IShipmentDataService? service = null, ShipmentModel? shipment = null)
    {
        InitializeComponent();
        BindingContext = new ShipmentEditViewModel(service ?? App.DataService, shipment);
    }

    private async void CancelClicked(object? sender, EventArgs e)
    {
        if (Navigation.NavigationStack.Count > 1) { await Navigation.PopAsync(); }
        else { await Shell.Current.GoToAsync("//shipments"); }
    }
}
