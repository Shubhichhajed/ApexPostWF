using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch;

public partial class LoginPage : ContentPage
{
    public LoginPage(string? sessionMessage = null)
    {
        InitializeComponent();
        var vm = new LoginViewModel(App.DataService);
        if (!string.IsNullOrEmpty(sessionMessage)) { vm.Message = sessionMessage; }
        BindingContext = vm;
    }
}
