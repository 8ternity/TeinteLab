using System.Globalization;
using System.Text.Json;

namespace TeinteLab.App;

/// <summary>
/// Persists user preferences (currently just the interface language) as JSON
/// under <c>%LocalAppData%\TeinteLab\preferences.json</c>. Reads and writes
/// are best-effort: without a saved choice the interface follows Windows.
/// </summary>
internal static class PreferencesStore
{
    private static readonly string PreferencesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TeinteLab",
        "preferences.json");

    /// <summary>The language chosen by the user, or the Windows one.</summary>
    public static AppLanguage LoadLanguage()
    {
        var systemLanguage = FromCulture(CultureInfo.CurrentUICulture);
        try
        {
            if (!File.Exists(PreferencesPath))
            {
                return systemLanguage;
            }

            using var stream = File.OpenRead(PreferencesPath);
            var preferences = JsonSerializer.Deserialize<PreferencesFile>(stream);
            return preferences?.Language switch
            {
                "en" => AppLanguage.English,
                "fr" => AppLanguage.French,
                _ => systemLanguage,
            };
        }
        catch
        {
            return systemLanguage;
        }
    }

    /// <summary>French for any French variant, English for everything else.</summary>
    internal static AppLanguage FromCulture(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "fr" ? AppLanguage.French : AppLanguage.English;

    public static void SaveLanguage(AppLanguage language)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
            using var stream = File.Create(PreferencesPath);
            JsonSerializer.Serialize(
                stream,
                new PreferencesFile(language == AppLanguage.English ? "en" : "fr"));
        }
        catch
        {
            // A language choice that does not persist is a minor inconvenience;
            // never fail startup over it.
        }
    }

    private sealed record PreferencesFile(string Language);
}
