using System.Globalization;
using System.Windows.Data;

namespace SonicZip.Helpers;

public class TimeSpanFormatConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is TimeSpan ts)
            return $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}";
        if (value is double seconds)
            return $"{(int)(seconds / 60):D2}:{(int)(seconds % 60):D2}";
        return "00:00";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
