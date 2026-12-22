using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace TeinteLab.Windows.Displays;

/// <summary>
/// Stable, file-name-safe identity for a display. The adapter LUID is not
/// stable across reboots, so persisted data must be keyed by the monitor's PnP
/// device path instead. The LUID-based name is kept for reading files written
/// by earlier versions.
/// </summary>
public static class DisplayProfileKey
{
    /// <summary>
    /// Stable key for a display: a digest of the monitor device path. Falls
    /// back to the legacy LUID key when the device path is unavailable.
    /// </summary>
    public static string ForDisplay(DisplayInfo display)
    {
        ArgumentNullException.ThrowIfNull(display);

        var devicePath = display.MonitorDevicePath;
        if (!string.IsNullOrWhiteSpace(devicePath))
        {
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(devicePath));
            return "monitor_" + Convert.ToHexString(digest)[..24];
        }

        return LegacyForId(display.Id);
    }

    /// <summary>Key written by earlier versions: <c>"{AdapterLuid:X16}_{SourceId}"</c>.</summary>
    public static string LegacyForId(DisplayId id) => id.ToString().Replace(':', '_');

    /// <summary>True for legacy keys such as <c>"0000000000010F83_0"</c>.</summary>
    public static bool IsLegacyLuidKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        var separator = key.LastIndexOf('_');
        if (separator != 16 || key.Length > 26)
        {
            return false;
        }

        return ulong.TryParse(
                   key.AsSpan(0, separator),
                   NumberStyles.HexNumber,
                   CultureInfo.InvariantCulture,
                   out _)
               && uint.TryParse(
                   key.AsSpan(separator + 1),
                   NumberStyles.None,
                   CultureInfo.InvariantCulture,
                   out _);
    }
}
