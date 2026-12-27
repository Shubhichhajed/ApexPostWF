using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

public sealed class CoordinatesToStringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        if (value is BranchLocation branch)
        {
            var latitudeHemisphere = branch.Latitude < 0 ? 'S' : 'N';
            var longitudeHemisphere = branch.Longitude < 0 ? 'W' : 'E';
            return $"{Math.Abs(branch.Latitude):0.0000}° {latitudeHemisphere}, {Math.Abs(branch.Longitude):0.0000}° {longitudeHemisphere}";
        }
        return value is string text && !string.IsNullOrWhiteSpace(text) ? text : "Location not recorded";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException("Coordinates are display-only.");
}
