using System;
using System.Globalization;
using System.Windows.Data;
using ServerDesk.Localization;

namespace ServerDesk.Wpf.Localization;

public sealed class ScreenStateConverter : IMultiValueConverter
{
    public object Convert(
        object[] values,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        return values[0] is string state ? ScreenStateText.Get(state) : "";
    }

    public object[] ConvertBack(
        object value,
        Type[] targetTypes,
        object parameter,
        CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}