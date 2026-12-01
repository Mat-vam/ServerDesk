using System.Globalization;
using System.Resources;

namespace ServerDesk.Localization;

public static class UiText
{
    private static readonly ResourceManager Resources = new(
        "ServerDesk.Localization.Strings",
        typeof(UiText).Assembly);

    private static CultureInfo _culture = CultureInfo.CurrentUICulture;

    public static string Language => _culture.TwoLetterISOLanguageName;

    public static string Get(string key)
    {
        return Resources.GetString(key, _culture)
            ?? throw new InvalidOperationException(
                $"Missing translation resource: {key}");
    }

    public static string Format(
        string key,
        params object?[] arguments)
    {
        return string.Format(
            _culture,
            Get(key),
            arguments);
    }

    public static void SetLanguage(string language)
    {
        if (language is not ("en" or "pl"))
        {
            throw new ArgumentException(
                "Supported languages: en, pl.",
                nameof(language));
        }

        CultureInfo culture = CultureInfo.GetCultureInfo(language);

        _culture = culture;

        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}