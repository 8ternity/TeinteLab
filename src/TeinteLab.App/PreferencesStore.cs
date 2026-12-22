using System.Text.Json;

namespace TeinteLab.App;

/// <summary>
/// Persists user preferences (currently just the interface language) as JSON
/// under <c>%LocalAppData%\TeinteLab\preferences.json</c>. Reads and writes
/// are best-effort: a missing or corrupt file falls back to French.
/// </summary>
internal static class PreferencesStore
{
    private static readonly string PreferencesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TeinteLab",
        "preferences.json");

    public static AppLanguage LoadLanguage()
    {
        try
        {
            if (!File.Exists(PreferencesPath))
            {
                return AppLanguage.French;
            }

            using var stream = File.OpenRead(PreferencesPath);
            var preferences = JsonSerializer.Deserialize<PreferencesFile>(stream);
            return preferences?.Language is "en" ? AppLanguage.English : AppLanguage.French;
        }
        catch
        {
            return AppLanguage.French;
        }
    }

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
