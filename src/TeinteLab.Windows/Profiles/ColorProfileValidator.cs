using System.Runtime.InteropServices;
using TeinteLab.Icc;
using TeinteLab.Windows.Interop;

namespace TeinteLab.Windows.Profiles;

/// <summary>Result of validating a profile both in managed code and with WCS.</summary>
public sealed record ProfileValidationResult(
    bool ManagedValid,
    IReadOnlyList<string> ManagedErrors,
    bool WindowsValid,
    int WindowsError);

/// <summary>Validates ICC profiles with the Windows Color System.</summary>
public static class ColorProfileValidator
{
    /// <summary>Runs the managed reader and the Windows colour subsystem on a file.</summary>
    public static ProfileValidationResult ValidateFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var bytes = File.ReadAllBytes(path);
        var errors = new List<string>();
        var managedValid = true;

        try
        {
            var reader = new IccProfileReader(bytes);
            errors.AddRange(reader.Validate());
            managedValid = errors.Count == 0;
        }
        catch (InvalidDataException ex)
        {
            managedValid = false;
            errors.Add(ex.Message);
        }

        var windowsValid = TryValidateWithWindows(bytes, out var windowsError);

        return new ProfileValidationResult(managedValid, errors, windowsValid, windowsError);
    }

    /// <summary>Validates an in-memory profile with the Windows colour subsystem.</summary>
    public static bool TryValidateWithWindows(byte[] profile, out int windowsError)
    {
        ArgumentNullException.ThrowIfNull(profile);
        windowsError = 0;

        var buffer = Marshal.AllocHGlobal(profile.Length);
        try
        {
            Marshal.Copy(profile, 0, buffer, profile.Length);

            var nativeProfile = new NativeProfile
            {
                Type = ColorProfileNative.ProfileMemoryBuffer,
                Data = buffer,
                DataSize = (uint)profile.Length,
            };

            var handle = ColorProfileNative.OpenColorProfileW(
                ref nativeProfile,
                ColorProfileNative.ProfileRead,
                0,
                0);

            if (handle == IntPtr.Zero)
            {
                windowsError = Marshal.GetLastWin32Error();
                return false;
            }

            try
            {
                if (ColorProfileNative.IsColorProfileValid(handle, out var valid) == 0)
                {
                    windowsError = Marshal.GetLastWin32Error();
                    return false;
                }

                if (valid == 0)
                {
                    windowsError = -1;
                }

                return valid != 0;
            }
            finally
            {
                _ = ColorProfileNative.CloseColorProfile(handle);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
