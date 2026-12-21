namespace ApexPost.Branch.Services;

public class AppApiException : Exception
{
    public int StatusCode { get; }
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }

    public AppApiException(int statusCode, string message, IReadOnlyDictionary<string, string[]>? validationErrors = null)
        : base(message)
    {
        StatusCode = statusCode;
        ValidationErrors = validationErrors ?? new Dictionary<string, string[]>();
    }
}
