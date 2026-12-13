using ApexPost.Admin.Security;
using ApexPost.Admin.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace ApexPost.Admin.Components;

/// <summary>
/// Base class for pages that call the API. One place turns every failure into an <see cref="ApiError"/>
/// for <c>ApiErrorAlert</c>, logs it without personal data, and sends the user to sign in again on 401.
/// </summary>
public abstract class ApiPageBase : ComponentBase
{
    [Inject] protected NavigationManager Navigation { get; set; } = default!;
    [Inject] private ILogger<ApiPageBase> Logger { get; set; } = default!;
    [CascadingParameter] private Task<AuthenticationState>? AuthenticationStateTask { get; set; }

    /// <summary>The last API failure, or null.</summary>
    protected ApiError? Error { get; set; }

    /// <summary>True while a call is in flight (buttons are disabled).</summary>
    protected bool Busy { get; private set; }

    /// <summary>Managers browse read-only; changes would be refused by the API with 403.</summary>
    protected async Task<bool> IsReadOnlyAsync()
    {
        if (AuthenticationStateTask is null)
            return true;
        var state = await AuthenticationStateTask;
        return SessionClaims.IsReadOnly(state.User);
    }

    /// <summary>Runs an API call; returns false (and sets <see cref="Error"/>) when it fails.</summary>
    protected async Task<bool> TryApiAsync(Func<Task> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Busy = true;
        Error = null;
        try
        {
            await call();
            return true;
        }
        catch (Exception ex) when (ApiErrorMapper.IsApiFailure(ex))
        {
            Error = ApiErrorMapper.From(ex);
            Logger.LogWarning("API call from {Page} failed with {StatusCode}: {Title}", GetType().Name, Error.Status, Error.Title);
            if (Error.IsUnauthorized)
                Navigation.NavigateTo(LoginRedirect.For(Navigation, expired: true), forceLoad: true);
            return false;
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>Runs an API call that returns a value; null when it failed.</summary>
    protected async Task<T?> TryApiAsync<T>(Func<Task<T>> call) where T : class
    {
        ArgumentNullException.ThrowIfNull(call);
        T? result = null;
        await TryApiAsync(async () => result = await call());
        return result;
    }
}
