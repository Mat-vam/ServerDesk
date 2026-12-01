using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Data;
using ServerDesk.Localization;

namespace ServerDesk.Wpf.Localization;

public sealed class TranslationSource : INotifyPropertyChanged
{
    public static TranslationSource Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private TranslationSource()
    {
    }

    public string this[string key] => UiText.Get(key);

    public void SetLanguage(string language)
    {
        UiText.SetLanguage(language);

        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs("Item[]"));
    }

    public static void SetStatus(TextBlock target, string key, params object[] arguments)
    {
        var binding = new Binding($"[{key}]")
        {
            Source = Instance,
            Mode = BindingMode.OneWay,
            Converter = new StatusFormatConverter(arguments)
        };

        BindingOperations.SetBinding(target, TextBlock.TextProperty, binding);
    }

    private sealed class StatusFormatConverter : IValueConverter
    {
        private readonly object[] _arguments;

        public StatusFormatConverter(object[] arguments)
        {
            _arguments = arguments;
        }

        public object Convert(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            object[] arguments = _arguments
                .Select(argument => argument is Exception exception
                    ? (object)ErrorText.Get(exception)
                    : argument)
                .ToArray();

            return string.Format(
                CultureInfo.GetCultureInfo(UiText.Language),
                (string)value,
                arguments);
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}