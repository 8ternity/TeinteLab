using System.Runtime.InteropServices;

namespace TeinteLab.Windows.Interop;

/// <summary>
/// Hand-written bindings for the Connecting and Configuring Displays (CCD) API.
/// All structures are blittable so the source-generated <see cref="LibraryImportAttribute"/>
/// marshalling can be used without runtime reflection.
/// </summary>
internal static partial class DisplayConfigNative
{
    internal const uint QdcOnlyActivePaths = 0x00000002;
    internal const int ErrorSuccess = 0;
    internal const int ErrorInsufficientBuffer = 122;

    internal const uint GetSourceName = 1;
    internal const uint GetTargetName = 2;
    internal const uint GetAdvancedColorInfo = 9;
    internal const uint GetSdrWhiteLevel = 11;

    [LibraryImport("user32.dll")]
    internal static partial int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [LibraryImport("user32.dll")]
    internal static partial int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DisplayConfigPathInfo[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DisplayConfigModeInfo[] modeInfoArray,
        IntPtr currentTopologyId);

    [LibraryImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static partial int DisplayConfigGetDeviceInfo(ref DisplayConfigSourceDeviceName deviceInfo);

    [LibraryImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static partial int DisplayConfigGetDeviceInfo(ref DisplayConfigTargetDeviceName deviceInfo);

    [LibraryImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static partial int DisplayConfigGetDeviceInfo(ref DisplayConfigAdvancedColorInfo deviceInfo);

    [LibraryImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static partial int DisplayConfigGetDeviceInfo(ref DisplayConfigSdrWhiteLevel deviceInfo);
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigRational
{
    public uint Numerator;
    public uint Denominator;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigPathSourceInfo
{
    public Luid AdapterId;
    public uint Id;
    public uint ModeInfoIdx;
    public uint StatusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigPathTargetInfo
{
    public Luid AdapterId;
    public uint Id;
    public uint ModeInfoIdx;
    public uint OutputTechnology;
    public uint Rotation;
    public uint Scaling;
    public DisplayConfigRational RefreshRate;
    public uint ScanLineOrdering;
    public int TargetAvailable;
    public uint StatusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigPathInfo
{
    public DisplayConfigPathSourceInfo SourceInfo;
    public DisplayConfigPathTargetInfo TargetInfo;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DisplayConfigModeInfo
{
    public uint InfoType;
    public uint Id;
    public Luid AdapterId;
    public fixed byte ModeInfo[48];
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigDeviceInfoHeader
{
    public uint Type;
    public uint Size;
    public Luid AdapterId;
    public uint Id;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DisplayConfigSourceDeviceName
{
    public DisplayConfigDeviceInfoHeader Header;
    public fixed char ViewGdiDeviceName[32];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DisplayConfigTargetDeviceName
{
    public DisplayConfigDeviceInfoHeader Header;
    public uint Flags;
    public uint OutputTechnology;
    public ushort EdidManufactureId;
    public ushort EdidProductCodeId;
    public uint ConnectorInstance;
    public fixed char MonitorFriendlyDeviceName[64];
    public fixed char MonitorDevicePath[128];
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigAdvancedColorInfo
{
    public DisplayConfigDeviceInfoHeader Header;

    /// <summary>
    /// Bit 0: advanced colour supported, bit 1: enabled, bit 2: wide colour enforced,
    /// bit 3: force disabled.
    /// </summary>
    public uint Value;

    public uint ColorEncoding;
    public uint BitsPerColorChannel;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DisplayConfigSdrWhiteLevel
{
    public DisplayConfigDeviceInfoHeader Header;

    /// <summary>SDR white level in units of 1/1000 of 80 nits.</summary>
    public uint SdrWhiteLevel;
}
