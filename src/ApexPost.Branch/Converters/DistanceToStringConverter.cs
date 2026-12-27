namespace ApexPost.Branch.Converters;

public sealed class DistanceToStringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value switch
    {
        double meters when meters < 1000 => $"{meters:0} m",
        double meters => $"{meters / 1000:0.0} km",
        _ => string.Empty
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException("Distance is display-only.");
}
