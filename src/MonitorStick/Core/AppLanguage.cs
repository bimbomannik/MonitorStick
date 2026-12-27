using System.Globalization;

namespace MonitorStick.Core;

public enum AppLanguage
{
    English,
    Czech,
}

public static class AppLanguageHelper
{
    public static string ToCode(AppLanguage language) => language switch
    {
        AppLanguage.Czech => "cs",
        _ => "en",
    };

    public static AppLanguage? ParseCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        string normalized = code.Trim().ToLowerInvariant();
        return normalized switch
        {
            "en" => AppLanguage.English,
            "cs" => AppLanguage.Czech,
            _ => null,
        };
    }

    public static AppLanguage DetectDefault(CultureInfo? culture = null)
    {
        CultureInfo target = culture ?? CultureInfo.CurrentUICulture;
        return string.Equals(target.TwoLetterISOLanguageName, "cs", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.Czech
            : AppLanguage.English;
    }
}
