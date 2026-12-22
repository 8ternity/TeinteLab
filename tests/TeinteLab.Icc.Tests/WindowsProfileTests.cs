using System.Runtime.InteropServices;
using TeinteLab.Icc;
using Xunit;

namespace TeinteLab.Icc.Tests;

/// <summary>
/// Integration checks against the Windows Color System. They are no-ops on other
/// operating systems so the test project still builds everywhere.
/// </summary>
public sealed class WindowsProfileTests
{
    private const uint ProfileMemoryBuffer = 2;
    private const uint ProfileRead = 1;

    [Fact]
    public void WindowsColorSystemAcceptsGeneratedProfile()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var bytes = IccProfileBuilder.BuildNeutral("TeinteLab Windows validation");
        var nativeBuffer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, nativeBuffer, bytes.Length);
            var nativeProfile = new NativeProfile
            {
                dwType = ProfileMemoryBuffer,
                pProfileData = nativeBuffer,
                cbDataSize = (uint)bytes.Length,
            };

            var handle = OpenColorProfileW(ref nativeProfile, ProfileRead, 0, 0);
            Assert.True(handle != IntPtr.Zero, $"OpenColorProfileW failed with Win32 error {Marshal.GetLastWin32Error()}.");

            try
            {
                Assert.True(IsColorProfileValid(handle, out var valid), "IsColorProfileValid failed.");
                Assert.True(valid, "Windows rejected the generated ICC profile as invalid.");
            }
            finally
            {
                Assert.True(CloseColorProfile(handle), "CloseColorProfile failed.");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(nativeBuffer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeProfile
    {
        public uint dwType;
        public IntPtr pProfileData;
        public uint cbDataSize;
    }

    [DllImport("mscms.dll", SetLastError = true)]
    private static extern IntPtr OpenColorProfileW(
        ref NativeProfile profile,
        uint desiredAccess,
        uint shareMode,
        uint creationMode);

    [DllImport("mscms.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsColorProfileValid(IntPtr profile, [MarshalAs(UnmanagedType.Bool)] out bool valid);

    [DllImport("mscms.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseColorProfile(IntPtr profile);
}
