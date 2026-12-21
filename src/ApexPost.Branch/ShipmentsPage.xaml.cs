using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentsPage : ContentPage
{
    public ShipmentsPage()
    {
        InitializeComponent();
        BindingContext = new ShipmentsViewModel(App.DataService);
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ShipmentsViewModel vm) { await vm.LoadAsync(); }
    }
}
