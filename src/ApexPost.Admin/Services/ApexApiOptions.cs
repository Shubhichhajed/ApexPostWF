namespace ApexPost.Admin.Services;

/// <summary>Reads and checks the API address. Only HTTPS is accepted, so the JWT is never sent in clear text.</summary>
public static class ApexApiOptions
{
    public const string BaseUrlKey = "ApexApi:BaseUrl";

    public static Uri ReadBaseUrl(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var value = configuration[BaseUrlKey];
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException($"{BaseUrlKey} must be an absolute https:// URL (for example https://localhost:7001/).");

        return uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
    }
}
