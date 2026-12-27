using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Email { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool CanRetry { get; set; }

    public LoginViewModel(IShipmentDataService service, string? sessionMessage = null)
    {
        _service = service;
        Message = sessionMessage ?? string.Empty;
    }

    private bool CanSignIn => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password) && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanSignIn), AllowConcurrentExecutions = false)]
    private async Task SignInAsync()
    {
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            var result = await _service.SignInAsync(Email, Password);
            if (result.Succeeded) { App.SetRootPage(new AppShell()); }
            else { Message = result.Message ?? "Sign-in failed"; }
        }
        catch (AppApiException ex)
        {
            Message = ex.StatusCode switch
            {
                401 => "Invalid email or password. Check the configured staff password.",
                403 => "This account is not permitted to sign in.",
                429 => "Too many attempts. Wait a minute and try again.",
                _ => ex.Message
            };
            CanRetry = ex.StatusCode == 0 || ex.StatusCode >= 500;
        }
        finally { IsBusy = false; }
    }
}
