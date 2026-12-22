using System.Runtime.InteropServices;

namespace TeinteLab.Windows.Interop;

internal enum WcsProfileManagementScope
{
    SystemWide = 0,
    CurrentUser = 1,
}

internal enum ColorProfileType
{
    Icc = 0,
}

internal enum ColorProfileSubtype
{
    Perceptual = 0,
    RelativeColorimetric = 1,
    Saturation = 2,
    AbsoluteColorimetric = 3,
    None = 4,
    RgbWorkingSpace = 5,
    CustomWorkingSpace = 6,
    StandardDisplayColorMode = 7,
    ExtendedDisplayColorMode = 8,
}

internal enum WcsDeviceCapabilitiesType
{
    VideoCardGammaTable = 1,
    MicrosoftHardwareColorV2 = 2,
}

[StructLayout(LayoutKind.Sequential)]
internal struct WcsDeviceMhc2Capabilities
{
    public uint Size;
    public int SupportsMhc2;
    public uint RegammaLutEntryCount;
    public uint CscXyzMatrixRows;
    public uint CscXyzMatrixColumns;
}

/// <summary>
/// Hand-written bindings for the modern Windows Color System (WCS) display
/// association APIs introduced with Windows 10 1809.
/// </summary>
internal static partial class ColorProfileNative
{
    internal const uint ProfileFilename = 1;
    internal const uint ProfileMemoryBuffer = 2;
    internal const uint ProfileRead = 1;
    internal const uint FileShareRead = 1;
    internal const uint OpenExisting = 3;

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileAddDisplayAssociation", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ColorProfileAddDisplayAssociation(
        WcsProfileManagementScope scope,
        string profileName,
        Luid targetAdapterId,
        uint sourceId,
        int setAsDefault,
        int associateAsAdvancedColor);

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileRemoveDisplayAssociation", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ColorProfileRemoveDisplayAssociation(
        WcsProfileManagementScope scope,
        string profileName,
        Luid targetAdapterId,
        uint sourceId,
        int disassociateAdvancedColor);

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileSetDisplayDefaultAssociation", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ColorProfileSetDisplayDefaultAssociation(
        WcsProfileManagementScope scope,
        string profileName,
        ColorProfileType profileType,
        ColorProfileSubtype profileSubtype,
        Luid targetAdapterId,
        uint sourceId);

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileGetDisplayDefault")]
    internal static partial int ColorProfileGetDisplayDefault(
        WcsProfileManagementScope scope,
        Luid targetAdapterId,
        uint sourceId,
        ColorProfileType profileType,
        ColorProfileSubtype profileSubtype,
        out IntPtr profileName);

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileGetDisplayList")]
    internal static partial int ColorProfileGetDisplayList(
        WcsProfileManagementScope scope,
        Luid targetAdapterId,
        uint sourceId,
        out IntPtr profileList,
        out uint profileCount);

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileGetDisplayUserScope")]
    internal static partial int ColorProfileGetDisplayUserScope(
        Luid targetAdapterId,
        uint sourceId,
        out WcsProfileManagementScope scope);

    [LibraryImport("mscms.dll", EntryPoint = "ColorProfileGetDeviceCapabilities")]
    internal static partial int ColorProfileGetDeviceCapabilities(
        WcsProfileManagementScope scope,
        Luid targetAdapterId,
        uint sourceId,
        WcsDeviceCapabilitiesType capabilitiesType,
        ref WcsDeviceMhc2Capabilities outputCapabilities);

    [LibraryImport("mscms.dll", EntryPoint = "InstallColorProfileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial int InstallColorProfile(string? machineName, string profileName);

    [LibraryImport("mscms.dll", EntryPoint = "UninstallColorProfileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial int UninstallColorProfile(string? machineName, string profileName, int deleteFile);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial IntPtr LocalFree(IntPtr memory);

    [LibraryImport("mscms.dll", SetLastError = true)]
    internal static partial IntPtr OpenColorProfileW(
        ref NativeProfile profile,
        uint desiredAccess,
        uint shareMode,
        uint creationMode);

    [LibraryImport("mscms.dll", SetLastError = true)]
    internal static partial int IsColorProfileValid(IntPtr profile, out int valid);

    [LibraryImport("mscms.dll", SetLastError = true)]
    internal static partial int CloseColorProfile(IntPtr profile);
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeProfile
{
    public uint Type;
    public IntPtr Data;
    public uint DataSize;
}
