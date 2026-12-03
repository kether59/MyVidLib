using System.Globalization;
using System.Windows.Data;

namespace MyVidLib.Wpf.Converters;

public sealed class InvertBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is bool booleanValue
            ? !booleanValue
            : throw new ArgumentException("The value must be a Boolean.", nameof(value));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is bool booleanValue
            ? !booleanValue
            : throw new ArgumentException("The value must be a Boolean.", nameof(value));
    }
}
