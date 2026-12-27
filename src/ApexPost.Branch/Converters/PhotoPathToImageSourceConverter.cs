namespace ApexPost.Branch.Converters;

public sealed class PhotoPathToImageSourceConverter : IValueConverter
{
    public ImageSource? Placeholder { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        if (value is string path && File.Exists(path)) { return ImageSource.FromFile(path); }
        return Placeholder;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException("Image sources are one-way values.");
}
