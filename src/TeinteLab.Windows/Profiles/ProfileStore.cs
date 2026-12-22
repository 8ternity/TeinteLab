using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TeinteLab.Color;
using TeinteLab.Icc;
using TeinteLab.Windows.Displays;

namespace TeinteLab.Windows.Profiles;

/// <summary>
/// One TeinteLab profile: the adjustments the user edits plus the ICC file they
/// are written to. A profile is what the profile selector in the window lists,
/// so the same display can keep several looks (one per use case) and switch
/// between them.
/// </summary>
public sealed class SavedProfile
{
    /// <summary>File-name-safe identifier, unique within the display folder.</summary>
    public string Key { get; set; } = "default";

    /// <summary>Name shown to the user and used as the ICC description.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>ICC file name (no path) written by TeinteLab for this profile.</summary>
    public string IccFileName { get; set; } = string.Empty;

    /// <summary>The adjustments themselves.</summary>
    public AdjustmentSettings Settings { get; set; } = AdjustmentSettings.Neutral;
}

/// <summary>
/// One profile stored for any display, with the folder key needed to delete
/// it without knowing which display it belongs to.
/// </summary>
public sealed record StoredProfile(string FolderKey, SavedProfile Profile);

/// <summary>
/// Stores the profiles of every display under
/// %APPDATA%\TeinteLab\profiles\{monitor-key}\{profile-key}.json.
///
/// The folder is keyed by the monitor's PnP device path (see
/// <see cref="DisplayProfileKey"/>) because the adapter LUID changes at every
/// boot. Profiles written by earlier versions lived directly in the profiles
/// folder and were keyed by the LUID: the first read seeds the new layout from
/// those files, so nothing is lost after the upgrade.
/// </summary>
public sealed class ProfileStore
{
    private const string DefaultKey = "default";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _directory;

    public ProfileStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TeinteLab",
            "profiles"))
    {
    }

    public ProfileStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
    }

    /// <summary>Root folder holding the per-display profile folders.</summary>
    public string ProfileDirectory => _directory;

    /// <summary>
    /// Lists the profiles of a display, seeding the new layout from the files
    /// written by earlier versions on first use. The result is ordered with the
    /// default profile first.
    /// </summary>
    public IReadOnlyList<SavedProfile> List(DisplayInfo display, string? activeIccFileName = null)
    {
        ArgumentNullException.ThrowIfNull(display);

        EnsureSeeded(display, activeIccFileName);
        return ReadAll(display);
    }

    /// <summary>Loads one profile by key, or null when it does not exist.</summary>
    public SavedProfile? Load(DisplayInfo display, string key)
    {
        ArgumentNullException.ThrowIfNull(display);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return TryRead(Path.Combine(FolderFor(display), key + ".json"));
    }

    /// <summary>
    /// Writes a profile and returns it with the key that was assigned. An empty
    /// key (new profile) derives a unique one from the name.
    /// </summary>
    public SavedProfile Save(DisplayInfo display, SavedProfile profile)
    {
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(profile);

        var folder = FolderFor(display);
        Directory.CreateDirectory(folder);

        var key = string.IsNullOrWhiteSpace(profile.Key)
            ? CreateKey(folder, profile.Name)
            : ToKey(profile.Key);

        var saved = new SavedProfile
        {
            Key = key,
            Name = profile.Name,
            IccFileName = profile.IccFileName,
            Settings = profile.Settings,
        };

        File.WriteAllText(
            Path.Combine(folder, key + ".json"),
            JsonSerializer.Serialize(saved, JsonOptions));

        return saved;
    }

    /// <summary>
    /// Lists every profile stored for every display, without seeding defaults
    /// for displays that have none (unlike <see cref="List"/>).
    /// </summary>
    public IReadOnlyList<StoredProfile> ListAll()
    {
        var found = new List<StoredProfile>();
        if (!Directory.Exists(_directory))
        {
            return found;
        }

        foreach (var folder in Directory.EnumerateDirectories(_directory))
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
            {
                var profile = TryRead(path);
                if (profile is null)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(profile.Key))
                {
                    profile.Key = Path.GetFileNameWithoutExtension(path);
                }

                found.Add(new StoredProfile(Path.GetFileName(folder), profile));
            }
        }

        return found
            .OrderBy(entry => entry.Profile.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(entry => entry.FolderKey, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Deletes one profile of a display.</summary>
    public void Delete(DisplayInfo display, string key)
    {
        ArgumentNullException.ThrowIfNull(display);
        Delete(DisplayProfileKey.ForDisplay(display), key);
    }

    /// <summary>Deletes one profile by its display-folder key and profile key.</summary>
    public void Delete(string folderKey, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var path = Path.Combine(_directory, folderKey, ToKey(key) + ".json");
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Turns a profile name into a safe file name fragment: replaces path
    /// separators and characters Windows rejects, trims trailing dots and caps
    /// the length so the .json/.icc paths stay well under MAX_PATH.
    /// </summary>
    public static string ToKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var c in name.Trim())
        {
            builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        }

        var safe = builder.ToString().Trim().TrimEnd('.');
        if (safe.Length > 60)
        {
            safe = safe[..60].TrimEnd();
        }

        return string.IsNullOrWhiteSpace(safe) ? "profil" : safe;
    }

    private string FolderFor(DisplayInfo display) =>
        Path.Combine(_directory, DisplayProfileKey.ForDisplay(display));

    private static string CreateKey(string folder, string name)
    {
        var baseKey = ToKey(name);
        var key = baseKey;
        var index = 2;

        // The default profile always keeps its reserved key.
        if (string.Equals(key, DefaultKey, StringComparison.OrdinalIgnoreCase))
        {
            key = baseKey + " (2)";
        }

        while (File.Exists(Path.Combine(folder, key + ".json")))
        {
            key = $"{baseKey} ({index++})";
        }

        return key;
    }

    private void EnsureSeeded(DisplayInfo display, string? activeIccFileName)
    {
        var folder = FolderFor(display);
        if (Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.json").Any())
        {
            return;
        }

        var iccFileName = IsTeinteLabProfile(activeIccFileName)
            ? Path.GetFileName(activeIccFileName!)
            : FindLegacyIcc(display) ?? $"TeinteLab_{DisplayProfileKey.ForDisplay(display)}.icc";

        Save(display, new SavedProfile
        {
            Key = DefaultKey,
            Name = Describe(display, iccFileName),
            IccFileName = iccFileName,
            Settings = ReadLegacySettings(display) ?? AdjustmentSettings.Neutral,
        });
    }

    /// <summary>
    /// Finds the ICC file written by earlier versions for this display when
    /// Windows currently associates a foreign profile (sRGB, a vendor
    /// calibration…). Those files are named TeinteLab_{oldLuid}_{sourceId}.icc;
    /// the source id alone identifies the display because the LUID is the same
    /// for every source of an adapter.
    /// </summary>
    private string? FindLegacyIcc(DisplayInfo display)
    {
        if (!Directory.Exists(_directory))
        {
            return null;
        }

        var suffix = "_" + display.Id.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".icc";
        var matches = new List<string>();

        foreach (var path in Directory.EnumerateFiles(_directory, "TeinteLab_*" + suffix))
        {
            var name = Path.GetFileName(path);
            const int PrefixLength = 10; // "TeinteLab_"

            if (name.Length <= PrefixLength + suffix.Length)
            {
                continue;
            }

            var key = name[PrefixLength..^4];
            if (DisplayProfileKey.IsLegacyLuidKey(key))
            {
                matches.Add(name);
            }
        }

        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>
    /// Name of the seeded default profile: the description already inside the
    /// ICC file when there is one, otherwise a display-based name.
    /// </summary>
    private string Describe(DisplayInfo display, string iccFileName)    {
        try
        {
            var path = Path.Combine(_directory, iccFileName);
            if (File.Exists(path))
            {
                var description = new IccProfileReader(File.ReadAllBytes(path)).ReadDescription();
                if (!string.IsNullOrWhiteSpace(description))
                {
                    return description.Trim();
                }
            }
        }
        catch (Exception)
        {
            // A damaged profile falls back to the display name.
        }

        return $"TeinteLab – {display.FriendlyName}";
    }

    /// <summary>
    /// Reads the settings saved by earlier versions: the monitor path key first,
    /// then the LUID key, then a unique file ending with the same source id
    /// (the LUID changes at every boot).
    /// </summary>
    private AdjustmentSettings? ReadLegacySettings(DisplayInfo display)
    {
        var candidates = new List<string>
        {
            Path.Combine(_directory, DisplayProfileKey.ForDisplay(display) + ".json"),
            Path.Combine(_directory, DisplayProfileKey.LegacyForId(display.Id) + ".json"),
        };

        if (Directory.Exists(_directory))
        {
            var suffix = "_" + display.Id.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json";
            var matches = Directory.GetFiles(_directory, "*" + suffix)
                .Where(path => DisplayProfileKey.IsLegacyLuidKey(Path.GetFileNameWithoutExtension(path)))
                .ToList();

            if (matches.Count == 1)
            {
                candidates.Add(matches[0]);
            }
        }

        foreach (var path in candidates)
        {
            var settings = TryReadSettings(path);
            if (settings is not null)
            {
                return settings;
            }
        }

        return null;
    }

    private static AdjustmentSettings? TryReadSettings(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AdjustmentSettings>(
                File.ReadAllText(path),
                JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private List<SavedProfile> ReadAll(DisplayInfo display)
    {
        var folder = FolderFor(display);
        var profiles = new List<SavedProfile>();

        if (!Directory.Exists(folder))
        {
            return profiles;
        }

        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            var profile = TryRead(path);
            if (profile is null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(profile.Key))
            {
                profile.Key = Path.GetFileNameWithoutExtension(path);
            }

            profiles.Add(profile);
        }

        return profiles
            .OrderBy(profile => string.Equals(profile.Key, DefaultKey, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(profile => profile.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static SavedProfile? TryRead(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SavedProfile>(
                File.ReadAllText(path),
                JsonOptions);
        }
        catch (JsonException)
        {
            // A corrupt profile must not block the display list.
            return null;
        }
    }

    private static bool IsTeinteLabProfile(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && fileName.StartsWith("TeinteLab_", StringComparison.OrdinalIgnoreCase)
        && fileName.EndsWith(".icc", StringComparison.OrdinalIgnoreCase);
}
