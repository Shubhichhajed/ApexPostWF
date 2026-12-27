using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentEditPage : ContentPage
{
    public ShipmentEditPage()
    {
        InitializeComponent();
        BindingContext = new ShipmentEditViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ShipmentEditViewModel vm) { await vm.LoadCommand.ExecuteAsync(null); }
    }

    private async void CancelClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
