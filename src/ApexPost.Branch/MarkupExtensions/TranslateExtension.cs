namespace ApexPost.Branch.MarkupExtensions;

[ContentProperty(nameof(Key))]
public class TranslateExtension : IMarkupExtension<string>
{
    public string Key { get; set; } = string.Empty;
    public string ProvideValue(IServiceProvider serviceProvider) => Key switch
    {
        "AppName" => "ApexPost Branch",
        "Refresh" => "Refresh",
        _ => Key
    };
    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
