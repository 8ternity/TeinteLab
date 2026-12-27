using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Interop;

namespace TeinteLab.Windows.Profiles;

/// <summary>
/// Thin, testable wrapper around the Windows Color System display association
/// APIs. Every method works on the target adapter LUID and source identifier
/// reported by <see cref="DisplayService"/>.
/// </summary>
public sealed class ColorProfileService
{
    private const uint MaxProfilesPerDisplay = 256;

    /// <summary>Returns the default profile for a display, or <see langword="null"/>.</summary>
    public string? GetDefaultProfile(
        DisplayId display,
        ProfileScope scope = ProfileScope.CurrentUser,
        ProfileSubtype subtype = ProfileSubtype.StandardDisplayColorMode)
    {
        var result = ColorProfileNative.ColorProfileGetDisplayDefault(
            ToNative(scope),
            ToNative(display),
            display.SourceId,
            ColorProfileType.Icc,
            ToNative(subtype),
            out var profileName);

        if (result < 0 || profileName == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(profileName);
        }
        finally
        {
            ColorProfileNative.LocalFree(profileName);
        }
    }

    /// <summary>Returns every profile associated with a display in the given scope.</summary>
    public IReadOnlyList<string> GetAssociatedProfiles(
        DisplayId display,
        ProfileScope scope = ProfileScope.CurrentUser)
    {
        var result = ColorProfileNative.ColorProfileGetDisplayList(
            ToNative(scope),
            ToNative(display),
            display.SourceId,
            out var profileList,
            out var profileCount);

        if (result < 0 || profileList == IntPtr.Zero)
        {
            return [];
        }

        try
        {
            var count = Math.Min(profileCount, MaxProfilesPerDisplay);
            var profiles = new List<string>((int)count);
            for (uint i = 0; i < count; i++)
            {
                var item = Marshal.ReadIntPtr(profileList, (int)i * IntPtr.Size);
                if (item == IntPtr.Zero)
                {
                    continue;
                }

                var name = Marshal.PtrToStringUni(item);
                if (!string.IsNullOrEmpty(name))
                {
                    profiles.Add(name);
                }
            }

            return profiles;
        }
        finally
        {
            // The documentation states that profileList is a single buffer that
            // must be freed with LocalFree; individual strings belong to it.
            ColorProfileNative.LocalFree(profileList);
        }
    }

    /// <summary>Returns the scope currently selected for the display.</summary>
    public ProfileScope GetUserScope(DisplayId display)
    {
        var result = ColorProfileNative.ColorProfileGetDisplayUserScope(
            ToNative(display),
            display.SourceId,
            out var scope);

        return result < 0 ? ProfileScope.CurrentUser : (ProfileScope)scope;
    }

    /// <summary>Queries the hardware colour correction capabilities of a display.</summary>
    public Mhc2Capability GetMhc2Capability(
        DisplayId display,
        ProfileScope scope = ProfileScope.CurrentUser)
    {
        var capabilities = new WcsDeviceMhc2Capabilities
        {
            Size = (uint)Marshal.SizeOf<WcsDeviceMhc2Capabilities>(),
        };

        var result = ColorProfileNative.ColorProfileGetDeviceCapabilities(
            ToNative(scope),
            ToNative(display),
            display.SourceId,
            WcsDeviceCapabilitiesType.MicrosoftHardwareColorV2,
            ref capabilities);

        if (result < 0)
        {
            return Mhc2Capability.Unknown;
        }

        return new Mhc2Capability(
            capabilities.SupportsMhc2 != 0,
            capabilities.RegammaLutEntryCount,
            capabilities.CscXyzMatrixRows,
            capabilities.CscXyzMatrixColumns);
    }

    /// <summary>
    /// Installs an ICC profile for the local machine. Requires administrator
    /// rights because the profile is copied to the system colour directory.
    /// </summary>
    /// <remarks>
    /// Re-installing a profile whose file name is already present in the
    /// system colour directory does <b>not</b> refresh the installed copy:
    /// <c>InstallColorProfileW</c> reports success but leaves the old file
    /// in place. When the source differs from the installed copy, the old
    /// one is uninstalled first so Windows really gets the new content.
    /// </remarks>
    public void InstallProfile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("ICC profile not found.", path);
        }

        var installedPath = SpoolPathFor(Path.GetFileName(path));
        if (string.Equals(
                Path.GetFullPath(path),
                Path.GetFullPath(installedPath),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (File.Exists(installedPath))
        {
            if (SameContent(path, installedPath))
            {
                return;
            }

            ReplaceInstalledProfile(Path.GetFileName(path), installedPath);
        }

        if (ColorProfileNative.InstallColorProfile(null, path) == 0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "InstallColorProfileW failed. TeinteLab must run as administrator to install profiles.");
        }
    }

    /// <summary>Where Windows copies an installed profile: the system colour directory.</summary>
    public static string SpoolPathFor(string profileFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileFileName);
        return Path.Combine(
            Environment.SystemDirectory,
            "spool",
            "drivers",
            "color",
            profileFileName);
    }

    private static bool SameContent(string first, string second)
    {
        try
        {
            using var firstStream = File.OpenRead(first);
            using var secondStream = File.OpenRead(second);
            return SHA256.HashData(firstStream)
                .AsSpan()
                .SequenceEqual(SHA256.HashData(secondStream));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void ReplaceInstalledProfile(string profileFileName, string installedPath)
    {
        try
        {
            UninstallProfile(profileFileName, deleteFile: true);
            return;
        }
        catch (Win32Exception)
        {
            // Fall through to a direct removal: the association is by file
            // name and the new copy is installed immediately afterwards.
        }

        try
        {
            File.Delete(installedPath);
        }
        catch (IOException)
        {
            // The install below will still report the real outcome.
        }
        catch (UnauthorizedAccessException)
        {
            // Same as above.
        }
    }

    /// <summary>Uninstalls an ICC profile from the local machine.</summary>
    public void UninstallProfile(string profileName, bool deleteFile = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);

        if (ColorProfileNative.UninstallColorProfile(null, profileName, deleteFile ? 1 : 0) == 0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "UninstallColorProfileW failed. TeinteLab must run as administrator to uninstall profiles.");
        }
    }

    /// <summary>Associates an installed profile with a display.</summary>
    public void Associate(
        DisplayId display,
        string profileName,
        ProfileScope scope = ProfileScope.CurrentUser,
        bool setAsDefault = true,
        bool advancedColor = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);

        var result = ColorProfileNative.ColorProfileAddDisplayAssociation(
            ToNative(scope),
            profileName,
            ToNative(display),
            display.SourceId,
            setAsDefault ? 1 : 0,
            advancedColor ? 1 : 0);

        ThrowIfFailed(result, nameof(ColorProfileNative.ColorProfileAddDisplayAssociation));
    }

    /// <summary>Removes the association between a profile and a display.</summary>
    public void Disassociate(
        DisplayId display,
        string profileName,
        ProfileScope scope = ProfileScope.CurrentUser,
        bool advancedColor = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);

        var result = ColorProfileNative.ColorProfileRemoveDisplayAssociation(
            ToNative(scope),
            profileName,
            ToNative(display),
            display.SourceId,
            advancedColor ? 1 : 0);

        ThrowIfFailed(result, nameof(ColorProfileNative.ColorProfileRemoveDisplayAssociation));
    }

    /// <summary>Marks an already associated profile as the display default.</summary>
    public void SetDefault(
        DisplayId display,
        string profileName,
        ProfileScope scope = ProfileScope.CurrentUser,
        ProfileSubtype subtype = ProfileSubtype.StandardDisplayColorMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);

        var result = ColorProfileNative.ColorProfileSetDisplayDefaultAssociation(
            ToNative(scope),
            profileName,
            ColorProfileType.Icc,
            ToNative(subtype),
            ToNative(display),
            display.SourceId);

        ThrowIfFailed(result, nameof(ColorProfileNative.ColorProfileSetDisplayDefaultAssociation));
    }

    private static Luid ToNative(DisplayId display) => Luid.FromInt64(display.AdapterLuid);

    private static WcsProfileManagementScope ToNative(ProfileScope scope) =>
        scope == ProfileScope.SystemWide
            ? WcsProfileManagementScope.SystemWide
            : WcsProfileManagementScope.CurrentUser;

    private static ColorProfileSubtype ToNative(ProfileSubtype subtype) => subtype switch
    {
        ProfileSubtype.Perceptual => ColorProfileSubtype.Perceptual,
        ProfileSubtype.RelativeColorimetric => ColorProfileSubtype.RelativeColorimetric,
        ProfileSubtype.Saturation => ColorProfileSubtype.Saturation,
        ProfileSubtype.AbsoluteColorimetric => ColorProfileSubtype.AbsoluteColorimetric,
        ProfileSubtype.ExtendedDisplayColorMode => ColorProfileSubtype.ExtendedDisplayColorMode,
        _ => ColorProfileSubtype.StandardDisplayColorMode,
    };

    private static void ThrowIfFailed(int hresult, string operation)
    {
        if (hresult >= 0)
        {
            return;
        }

        var code = hresult.ToString("X8", CultureInfo.InvariantCulture);
        throw new InvalidOperationException($"{operation} failed with HRESULT 0x{code}.");
    }
}
