using System.Globalization;
using System.IO;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;
using TeinteLab.Windows.Safety;

namespace TeinteLab.App;

/// <summary>
/// Elevated helper used when a display is managed in the system-wide colour
/// scope: installing and associating profiles there requires administrator
/// rights, so the main instance relaunches the exe with "runas" and this code
/// performs the operation without showing any UI.
/// </summary>
internal static class ProfileBootstrap
{
    /// <summary>
    /// Installs and associates <paramref name="profilePath"/> with the display
    /// identified by its adapter LUID and source identifier.
    /// Returns 0 on success, 1 on failure and 2 for invalid arguments.
    /// </summary>
    public static int Apply(string profilePath, string adapterLuid, string sourceId, string statusFile)
    {
        try
        {
            if (!long.TryParse(adapterLuid, NumberStyles.Integer, CultureInfo.InvariantCulture, out var luid)
                || !uint.TryParse(sourceId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var source))
            {
                WriteStatus(statusFile, "Identifiant d'écran invalide.");
                return 2;
            }

            var display = new DisplayService().EnumerateDisplays()
                .FirstOrDefault(candidate => candidate.Id.AdapterLuid == luid && candidate.Id.SourceId == source);

            if (display is null)
            {
                WriteStatus(statusFile, "Écran introuvable (déconnecté ?).");
                return 2;
            }

            if (!File.Exists(profilePath))
            {
                WriteStatus(statusFile, "Profil ICC introuvable.");
                return 2;
            }

            var profiles = new ColorProfileService();
            var scope = profiles.GetUserScope(display.Id);
            var safety = new SafetyService(new SafetyJournal(), profiles);

            profiles.InstallProfile(profilePath);
            safety.ApplyProfile(display, Path.GetFileName(profilePath), scope);

            WriteStatus(statusFile, "OK");
            return 0;
        }
        catch (Exception ex)
        {
            WriteStatus(statusFile, ex.Message);
            return 1;
        }
    }

    /// <summary>
    /// Removes a TeinteLab profile from every display and from the system
    /// colour directory. Returns 0 on success and 1 on failure.
    /// </summary>
    public static int Remove(string iccFileName, string statusFile)
    {
        try
        {
            var profiles = new ColorProfileService();
            var remover = new ProfileRemover(profiles, new SafetyService(new SafetyJournal(), profiles));

            if (!remover.TryRemove(new DisplayService().EnumerateDisplays(), iccFileName, elevated: true))
            {
                WriteStatus(statusFile, "Windows n'a pas retiré le profil.");
                return 1;
            }

            WriteStatus(statusFile, "OK");
            return 0;
        }
        catch (Exception ex)
        {
            WriteStatus(statusFile, ex.Message);
            return 1;
        }
    }

    private static void WriteStatus(string path, string message)
    {
        try
        {
            File.WriteAllText(path, message);
        }
        catch
        {
            // The status file is best effort: the exit code still reports failure.
        }
    }
}
