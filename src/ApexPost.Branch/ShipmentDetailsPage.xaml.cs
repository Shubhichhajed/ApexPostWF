using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentDetailsPage : ContentPage
{
    private readonly IShipmentDataService _service;
    private ShipmentModel _shipment;

    public ShipmentDetailsPage(IShipmentDataService service, ShipmentModel shipment)
    {
        InitializeComponent(); _service = service; _shipment = shipment;
        BindingContext = new ShipmentDetailsViewModel(service, shipment);
        ShowOverview();
    }
    protected override async void OnAppearing() { base.OnAppearing(); if (BindingContext is ShipmentDetailsViewModel vm) { await vm.LoadAsync(); } }

    private void OverviewClicked(object? sender, EventArgs e) => ShowOverview();
    private void ScansClicked(object? sender, EventArgs e)
    {
        ContentHost.Content = new CollectionView
        {
            ItemsSource = ((ShipmentDetailsViewModel)BindingContext).Scans,
            ItemTemplate = new DataTemplate(() =>
            {
                var root = new VerticalStackLayout { Padding = new Thickness(12), Spacing = 4 };
                root.Add(new Label { FontAttributes = FontAttributes.Bold }.Bind(Label.TextProperty, "ScanType"));
                root.Add(new Label().Bind(Label.TextProperty, "Location"));
                root.Add(new Label().Bind(Label.TextProperty, "ScannedAtUtc"));
                return root;
            })
        };
    }
    private async void EditClicked(object? sender, EventArgs e)
    {
        if (BindingContext is ShipmentDetailsViewModel vm) { await Navigation.PushAsync(new ShipmentEditPage(_service, vm.Shipment)); }
    }
    private void ShowOverview()
    {
        ContentHost.Content = new ScrollView
        {
            Content = new Grid
            {
                Padding = new Thickness(16), RowSpacing = 10, ColumnSpacing = 12,
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
                RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
                Children =
                {
                    CreateDetail(0, "Tracking", nameof(ShipmentModel.TrackingNumber)), CreateDetail(1, "Status", nameof(ShipmentModel.Status)),
                    CreateDetail(2, "Recipient", nameof(ShipmentModel.RecipientName)), CreateDetail(3, "Address", nameof(ShipmentModel.RecipientAddress)),
                    CreateDetail(4, "City", nameof(ShipmentModel.RecipientCity))
                }
            }
        };
    }
    private View CreateDetail(int row, string title, string binding)
    {
        var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) } };
        grid.Add(new Label { Text = title, TextColor = Colors.Gray });
        var value = new Label { FontAttributes = FontAttributes.Bold }.Bind(Label.TextProperty, binding); grid.Add(value, 0, 1);
        Grid.SetRow(grid, row); return grid;
    }
}

internal static class BindExtensions
{
    public static T Bind<T>(this T view, BindableProperty property, string path) where T : BindableObject { view.SetBinding(property, path); return view; }
}
