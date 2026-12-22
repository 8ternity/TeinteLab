using System.ComponentModel;
using System.Runtime.InteropServices;
using TeinteLab.Windows.Interop;

namespace TeinteLab.Windows.Displays;

/// <summary>Enumerates the active display paths through the CCD API.</summary>
public sealed class DisplayService
{
    private const int MaxEnumerationAttempts = 4;

    public IReadOnlyList<DisplayInfo> EnumerateDisplays()
    {
        for (var attempt = 0; attempt < MaxEnumerationAttempts; attempt++)
        {
            var sizeResult = DisplayConfigNative.GetDisplayConfigBufferSizes(
                DisplayConfigNative.QdcOnlyActivePaths,
                out var pathCount,
                out var modeCount);

            if (sizeResult != DisplayConfigNative.ErrorSuccess)
            {
                throw new Win32Exception(sizeResult, "GetDisplayConfigBufferSizes failed.");
            }

            var paths = new DisplayConfigPathInfo[pathCount];
            var modes = new DisplayConfigModeInfo[modeCount];

            var queryResult = DisplayConfigNative.QueryDisplayConfig(
                DisplayConfigNative.QdcOnlyActivePaths,
                ref pathCount,
                paths,
                ref modeCount,
                modes,
                IntPtr.Zero);

            if (queryResult == DisplayConfigNative.ErrorInsufficientBuffer)
            {
                // The topology changed between the two calls. Retry with fresh sizes.
                continue;
            }

            if (queryResult != DisplayConfigNative.ErrorSuccess)
            {
                throw new Win32Exception(queryResult, "QueryDisplayConfig failed.");
            }

            var displays = new List<DisplayInfo>((int)pathCount);
            for (var i = 0; i < pathCount; i++)
            {
                var display = TryCreate(paths[i]);
                if (display is not null)
                {
                    displays.Add(display);
                }
            }

            return displays;
        }

        throw new InvalidOperationException("The display topology kept changing; could not enumerate displays.");
    }

    /// <summary>
    /// Returns the physical-pixel rectangle of the monitor whose GDI device name
    /// matches, for example <c>\\.\DISPLAY1</c>.
    /// </summary>
    public global::Windows.Graphics.RectInt32 GetMonitorBounds(string gdiDeviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gdiDeviceName);

        global::Windows.Graphics.RectInt32 bounds = default;
        var found = false;

        User32Native.MonitorEnumProc callback = (monitor, _, _, _) =>
        {
            var info = new User32Native.MONITORINFOEX
            {
                Size = (uint)Marshal.SizeOf<User32Native.MONITORINFOEX>(),
            };

            if (User32Native.GetMonitorInfo(monitor, ref info)
                && string.Equals(info.DeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
            {
                bounds = new global::Windows.Graphics.RectInt32(
                    info.Monitor.Left,
                    info.Monitor.Top,
                    info.Monitor.Right - info.Monitor.Left,
                    info.Monitor.Bottom - info.Monitor.Top);
                found = true;
                return false;
            }

            return true;
        };

        User32Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);

        if (!found)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Moniteur introuvable : {gdiDeviceName}.");
        }

        return bounds;
    }

    private static unsafe DisplayInfo? TryCreate(in DisplayConfigPathInfo path)
    {
        if (path.TargetInfo.TargetAvailable == 0)
        {
            return null;
        }

        var sourceName = new DisplayConfigSourceDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = DisplayConfigNative.GetSourceName,
                Size = (uint)sizeof(DisplayConfigSourceDeviceName),
                AdapterId = path.SourceInfo.AdapterId,
                Id = path.SourceInfo.Id,
            },
        };

        var gdiName = string.Empty;
        if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref sourceName) == DisplayConfigNative.ErrorSuccess)
        {
            gdiName = NativeString.Read(sourceName.ViewGdiDeviceName, 32);
        }

        var targetName = new DisplayConfigTargetDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = DisplayConfigNative.GetTargetName,
                Size = (uint)sizeof(DisplayConfigTargetDeviceName),
                AdapterId = path.TargetInfo.AdapterId,
                Id = path.TargetInfo.Id,
            },
        };

        var friendlyName = string.Empty;
        var devicePath = string.Empty;
        if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref targetName) == DisplayConfigNative.ErrorSuccess)
        {
            friendlyName = NativeString.Read(targetName.MonitorFriendlyDeviceName, 64);
            devicePath = NativeString.Read(targetName.MonitorDevicePath, 128);
        }

        var advancedColor = new DisplayConfigAdvancedColorInfo
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = DisplayConfigNative.GetAdvancedColorInfo,
                Size = (uint)sizeof(DisplayConfigAdvancedColorInfo),
                AdapterId = path.TargetInfo.AdapterId,
                Id = path.TargetInfo.Id,
            },
        };

        var advancedColorSupported = false;
        var advancedColorEnabled = false;
        var bitsPerChannel = 0u;
        if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref advancedColor) == DisplayConfigNative.ErrorSuccess)
        {
            advancedColorSupported = (advancedColor.Value & 0x1) != 0;
            advancedColorEnabled = (advancedColor.Value & 0x2) != 0;
            bitsPerChannel = advancedColor.BitsPerColorChannel;
        }

        var sdrWhiteLevel = new DisplayConfigSdrWhiteLevel
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = DisplayConfigNative.GetSdrWhiteLevel,
                Size = (uint)sizeof(DisplayConfigSdrWhiteLevel),
                AdapterId = path.TargetInfo.AdapterId,
                Id = path.TargetInfo.Id,
            },
        };

        var sdrNits = 0.0;
        if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref sdrWhiteLevel) == DisplayConfigNative.ErrorSuccess)
        {
            sdrNits = sdrWhiteLevel.SdrWhiteLevel / 1000.0 * 80.0;
        }

        if (string.IsNullOrEmpty(friendlyName))
        {
            friendlyName = string.IsNullOrEmpty(devicePath) ? gdiName : devicePath;
        }

        return new DisplayInfo
        {
            GdiDeviceName = gdiName,
            FriendlyName = friendlyName,
            MonitorDevicePath = devicePath,
            Id = new DisplayId(path.TargetInfo.AdapterId.ToInt64(), path.SourceInfo.Id),
            TargetId = path.TargetInfo.Id,
            AdvancedColorSupported = advancedColorSupported,
            AdvancedColorEnabled = advancedColorEnabled,
            BitsPerColorChannel = bitsPerChannel,
            SdrWhiteLevelNits = sdrNits,
        };
    }
}
