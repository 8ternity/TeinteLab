using System.ComponentModel;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;

namespace TeinteLab.Windows.Safety;

/// <summary>
/// Removes a TeinteLab profile from Windows: its display associations, then the
/// copy in the system colour directory. The outcome is always read back,
/// because without administrator rights Windows can report success for a
/// system-wide association and leave it in place.
/// </summary>
public sealed class ProfileRemover
{
    private readonly ColorProfileService profiles;
    private readonly SafetyService safety;

    public ProfileRemover(ColorProfileService profiles, SafetyService safety)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(safety);

        this.profiles = profiles;
        this.safety = safety;
    }

    /// <summary>
    /// Removes <paramref name="iccFileName"/> from Windows. Returns
    /// <see langword="false"/> when something is left, which without
    /// <paramref name="elevated"/> means administrator rights are needed.
    /// </summary>
    public bool TryRemove(IReadOnlyList<DisplayInfo> displays, string iccFileName, bool elevated)
    {
        ArgumentNullException.ThrowIfNull(displays);
        ThrowIfNotTeinteLabFile(iccFileName);

        foreach (var display in displays)
        {
            foreach (var scope in RemovableScopes(display, elevated))
            {
                if (!IsAssociated(display, iccFileName, scope))
                {
                    continue;
                }

                try
                {
                    safety.RemoveProfile(display, iccFileName, scope);
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    // The check below reports what is really left.
                }
            }
        }

        if (IsInUse(displays, iccFileName))
        {
            return false;
        }

        var installedPath = ColorProfileService.SpoolPathFor(iccFileName);
        if (File.Exists(installedPath))
        {
            try
            {
                profiles.UninstallProfile(iccFileName, deleteFile: true);
            }
            catch (Win32Exception)
            {
                // Same as above.
            }
        }

        return !File.Exists(installedPath);
    }

    /// <summary>True while a display still uses or lists the profile.</summary>
    private bool IsInUse(IReadOnlyList<DisplayInfo> displays, string iccFileName) =>
        displays.Any(display =>
            IsAssociated(display, iccFileName, profiles.GetUserScope(display.Id)));

    private ProfileScope[] RemovableScopes(DisplayInfo display, bool elevated)
    {
        if (elevated)
        {
            return [ProfileScope.SystemWide, ProfileScope.CurrentUser];
        }

        return profiles.GetUserScope(display.Id) == ProfileScope.CurrentUser
            ? [ProfileScope.CurrentUser]
            : [];
    }

    private bool IsAssociated(DisplayInfo display, string iccFileName, ProfileScope scope) =>
        profiles.GetAssociatedProfiles(display.Id, scope)
            .Append(profiles.GetDefaultProfile(display.Id, scope))
            .Any(name => string.Equals(name, iccFileName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The elevated helper receives the name on its command line: only ever
    /// touch files TeinteLab wrote, inside the system colour directory.
    /// </summary>
    private static void ThrowIfNotTeinteLabFile(string iccFileName)
    {
        if (!TeinteLabProfileNames.IsTeinteLabProfile(iccFileName)
            || iccFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException($"Not a TeinteLab profile: '{iccFileName}'.", nameof(iccFileName));
        }
    }
}
