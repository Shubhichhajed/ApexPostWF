namespace ApexPost.Branch;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        UserLabel.Text = App.DataService.DisplayName ?? "Staff";
        RegisterRoutes();
    }

    private static bool _routesRegistered;

    private static void RegisterRoutes()
    {
        if (_routesRegistered) { return; }
        Routing.RegisterRoute("shipment-details", typeof(ShipmentDetailsPage));
        Routing.RegisterRoute("shipment-edit", typeof(ShipmentEditPage));
        Routing.RegisterRoute("scanner", typeof(ScannerPage));
        Routing.RegisterRoute("intake", typeof(IntakePage));
        Routing.RegisterRoute("dispatch-bag", typeof(DispatchBagPage));
        Routing.RegisterRoute("bag-summary", typeof(BagSummaryPage));
        Routing.RegisterRoute("label", typeof(ShipmentLabelPage));
        Routing.RegisterRoute("csv-import", typeof(CsvImportPage));
        Routing.RegisterRoute("branch-finder", typeof(BranchFinderPage));
        Routing.RegisterRoute("day-report", typeof(DayReportPage));
        _routesRegistered = true;
    }
}
