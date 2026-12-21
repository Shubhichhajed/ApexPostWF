using System.Globalization;

namespace ApexPost.Branch.Converters;

public class StatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value?.ToString() ?? "";
        return status switch
        {
            "Delivered" => Colors.LimeGreen,
            "Failed" => Colors.Crimson,
            "InTransit" or "OutForDelivery" => Colors.DodgerBlue,
            "PickedUp" => Colors.Orange,
            _ => Colors.MediumPurple
        };
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class WeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => $"{value:0.00} kg";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
