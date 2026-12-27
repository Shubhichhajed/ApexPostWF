namespace ApexPost.Branch.Converters;

public sealed class BagCountToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
    {
        if (value is not int count || parameter is not int limit || limit <= 0) { return Colors.Transparent; }
        return count >= limit ? Color.FromArgb("#B3261E") : count >= limit * 0.8 ? Color.FromArgb("#B26A00") : Color.FromArgb("#25824A");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException("Bag status is one-way.");
}
