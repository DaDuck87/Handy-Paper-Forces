using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace HandyPaperForces.Converters;

public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
        => value == null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (parameter != null && string.Equals(parameter.ToString(), "invert", StringComparison.OrdinalIgnoreCase))
            flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

// Nav-rail "active page" highlighting: compares the bound ActiveNav key against the
// ConverterParameter (the key for that particular nav button) and returns the matching
// chip/stripe/text color, mirroring the old app's ".quick button.active" look.
public class ActiveNavBackgroundConverter : IValueConverter
{
    private static readonly Brush Chip = new SolidColorBrush(Color.FromRgb(0xED, 0xF3, 0xF6));

    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
        => IsActive(value, parameter) ? Chip : Brushes.Transparent;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();

    internal static bool IsActive(object? value, object? parameter)
        => parameter != null && string.Equals(value?.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
}

public class ActiveNavStripeConverter : IValueConverter
{
    private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(0x00, 0x38, 0xA8));

    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
        => ActiveNavBackgroundConverter.IsActive(value, parameter) ? Blue : Brushes.Transparent;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class ActiveNavForegroundConverter : IValueConverter
{
    private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(0x00, 0x38, 0xA8));
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x0F, 0x2A, 0x5E));

    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
        => ActiveNavBackgroundConverter.IsActive(value, parameter) ? Blue : Ink;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

// Visible when the bound DocType equals the ConverterParameter string ("Invoice"/"Estimate").
public class DocTypeEqualsVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || parameter == null) return Visibility.Collapsed;
        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
