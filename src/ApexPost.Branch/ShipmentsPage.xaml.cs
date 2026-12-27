using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class ShipmentsPage : ContentPage
{
    public ShipmentsPage()
    {
        InitializeComponent();
        BindingContext = new ShipmentsViewModel();
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ShipmentsViewModel vm) { await vm.LoadCommand.ExecuteAsync(null); }
    }

    private async void StatusFilterClicked(object? sender, EventArgs e)
    {
        if (sender is Button button && BindingContext is ShipmentsViewModel vm)
        {
            await vm.FilterStatusCommand.ExecuteAsync(button.Text);
        }
    }
}
