using ApexPost.Branch.Services;

namespace ApexPost.Branch;

public partial class AppShell : Shell
{
    public AppShell(IShipmentDataService service)
    {
        InitializeComponent();
        UserLabel.Text = service.DisplayName ?? "Staff";
        Routing.RegisterRoute("details", typeof(ShipmentDetailsPage));
    }
}
