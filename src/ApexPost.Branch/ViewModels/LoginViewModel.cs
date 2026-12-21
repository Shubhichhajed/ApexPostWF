using ApexPost.Branch.MVVM;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public class LoginViewModel : ObservableObject
{
    private readonly IShipmentDataService _service;
    private string _email = string.Empty, _password = string.Empty, _message = string.Empty;
    private bool _isBusy, _canRetry;

    public LoginViewModel(IShipmentDataService service)
    {
        _service = service;
        SignInCommand = new AsyncRelayCommand(async _ => await SignInAsync(), _ => CanSignIn);
    }

    public string Email
    {
        get => _email;
        set { if (SetProperty(ref _email, value)) { RaiseSignInCanExecute(); } }
    }
    public string Password { get => _password; set { if (SetProperty(ref _password, value)) { RaiseSignInCanExecute(); } } }
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public bool CanRetry { get => _canRetry; private set => SetProperty(ref _canRetry, value); }
    public AsyncRelayCommand SignInCommand { get; }
    private bool CanSignIn => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password) && !IsBusy;
    private void RaiseSignInCanExecute() => SignInCommand.RaiseCanExecuteChanged();

    public async Task SignInAsync()
    {
        if (IsBusy) { return; }
        IsBusy = true;
        CanRetry = false;
        Message = string.Empty;
        try
        {
            var result = await _service.SignInAsync(Email, Password);
            if (result.Succeeded) { App.SetRootPage(new AppShell(_service)); }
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
        finally { IsBusy = false; RaiseSignInCanExecute(); }
    }
}
