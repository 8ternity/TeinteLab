using System.Globalization;

namespace TeinteLab.Windows.Displays;

/// <summary>Description of an active display path.</summary>
public sealed record DisplayInfo
{
    /// <summary>GDI device name, for example <c>\\.\DISPLAY1</c>.</summary>
    public required string GdiDeviceName { get; init; }

    /// <summary>Friendly name reported by the monitor EDID, or the device path.</summary>
    public required string FriendlyName { get; init; }

    /// <summary>PnP device path of the monitor, when available.</summary>
    public required string MonitorDevicePath { get; init; }

    /// <summary>Identity used by the Windows Color System.</summary>
    public required DisplayId Id { get; init; }

    /// <summary>VidPn target identifier (not used by the colour APIs).</summary>
    public uint TargetId { get; init; }

    public bool AdvancedColorSupported { get; init; }

    public bool AdvancedColorEnabled { get; init; }

    public uint BitsPerColorChannel { get; init; }

    /// <summary>Current SDR white level in nits, when the OS reports it.</summary>
    public double SdrWhiteLevelNits { get; init; }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{FriendlyName} ({GdiDeviceName})");
}
