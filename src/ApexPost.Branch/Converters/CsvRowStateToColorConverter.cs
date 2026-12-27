namespace ApexPost.Branch.Converters;

public sealed class CsvRowStateToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value?.ToString() switch
        {
            "Valid" or "Imported" => Color.FromArgb("#25824A"),
            "Invalid" or "Conflict" or "Failed" => Color.FromArgb("#B3261E"),
            "Importing" => Color.FromArgb("#B26A00"),
            _ => Color.FromArgb("#777777")
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException("Import states are one-way values.");
}
