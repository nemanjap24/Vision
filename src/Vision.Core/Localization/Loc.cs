using System.Globalization;
using System.Resources;

namespace Vision.Desktop.Localization;

public sealed record LanguageInfo(string Code, string NativeName);

public static class Loc
{
    public const string Polish = "pl";
    public const string English = "en";
    private const string Chinese = "zh-Hans";

    public static IReadOnlyList<LanguageInfo> Languages { get; } =
    [
        new(Polish, "Polski"),
        new(English, "English"),
        new("fr", "Français"),
        new("de", "Deutsch"),
        new("es", "Español"),
        new("pt", "Português"),
        new("it", "Italiano"),
        new("cs", "Čeština"),
        new("tr", "Türkçe"),
        new("ja", "日本語"),
        new(Chinese, "简体中文"),
    ];

    private static readonly ResourceManager Resources = new("Vision.Desktop.Localization.Strings", typeof(Loc).Assembly);
    private static readonly CultureInfo SystemCulture = CultureInfo.CurrentUICulture;

    public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentUICulture;

    public static event Action? LanguageChanged;

    public static void Initialize(string? language) => Apply(language);

    public static void SetLanguage(string? language)
    {
        if (Apply(language))
        {
            LocSource.Instance.Refresh();
            LanguageChanged?.Invoke();
        }
    }

    // Texts that mention Windows or Softcam have a separate "<key>.Mac" version.
    private static readonly bool IsMac = OperatingSystem.IsMacOS();

    public static string T(string key) =>
        (IsMac ? Resources.GetString(key + ".Mac", Culture) : null) ?? Resources.GetString(key, Culture) ?? key;

    public static string T(string key, params object?[] args) => string.Format(Culture, T(key), args);

    private static bool Apply(string? language)
    {
        var culture = CultureInfo.GetCultureInfo(Resolve(language));
        if (Equals(culture, Culture)) return false;

        Culture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
        return true;
    }

    private static string Resolve(string? language)
    {
        if (language is not null && Languages.Any(l => l.Code == language))
            return language;

        var system = SystemCulture.TwoLetterISOLanguageName;
        if (system == "zh")
            return Chinese;

        return Languages.Any(l => l.Code == system) ? system : English;
    }
}
