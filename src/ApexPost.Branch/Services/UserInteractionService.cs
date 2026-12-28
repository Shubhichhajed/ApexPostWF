namespace ApexPost.Branch.Services;

public sealed class UserInteractionService
{
    public Task<bool> DisplayAlertAsync(string title, string message, string accept, string cancel)
    {
        var page = GetCurrentPage();
        return page.DisplayAlertAsync(title, message, accept, cancel);
    }

    public Task DisplayAlertAsync(string title, string message, string cancel)
    {
        var page = GetCurrentPage();
        return page.DisplayAlertAsync(title, message, cancel);
    }

    private static Page GetCurrentPage()
    {
        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        return page ?? throw new InvalidOperationException("No active page is available to display this prompt.");
    }
}
