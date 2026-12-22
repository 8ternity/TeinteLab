using System.ComponentModel;
using System.Runtime.InteropServices;
using TeinteLab.Color;
using TeinteLab.Windows.Interop;

namespace TeinteLab.Windows.Displays;

/// <summary>
/// Applies gamma ramps to a physical monitor through SetDeviceGammaRamp, giving
/// live feedback while the user drags the adjustment sliders. The ramp is
/// session state: it disappears on sign-out or driver reset, which is why the
/// committed path remains the ICC profile.
/// </summary>
public static class GammaRampService
{
    private static ushort[]? _identity;

    /// <summary>Outcome of applying a live gamma ramp preview.</summary>
    public enum LiveApplyResult
    {
        Applied,
        ClampedToDriverLimits,
    }

    /// <summary>Applies the ramps derived from the given adjustments to one monitor.</summary>
    public static void Apply(string gdiDeviceName, AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ApplyRamp(gdiDeviceName, GammaRampBuilder.Build(settings));
    }

    /// <summary>
    /// Applies a live preview ramp, blending toward identity if Windows rejects
    /// an extreme curve (for example when a channel endpoint drops below 32768).
    /// Throws only if the driver rejects even the identity ramp.
    /// </summary>
    public static LiveApplyResult ApplyLive(string gdiDeviceName, AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var target = GammaRampBuilder.Build(settings);
        try
        {
            ApplyRamp(gdiDeviceName, target);
            return LiveApplyResult.Applied;
        }
        catch (Win32Exception)
        {
            // Verify that the display accepts gamma ramps at all before
            // searching for the closest driver-accepted curve.
            ApplyRamp(gdiDeviceName, Identity);

            var low = 0.0;
            var high = 1.0;
            ushort[]? best = null;
            for (var step = 0; step < 6; step++)
            {
                var mid = (low + high) * 0.5;
                var candidate = BlendWithIdentity(target, mid);
                try
                {
                    ApplyRamp(gdiDeviceName, candidate);
                    best = candidate;
                    low = mid;
                }
                catch (Win32Exception)
                {
                    high = mid;
                }
            }

            if (best is not null)
            {
                ApplyRamp(gdiDeviceName, best);
            }

            return LiveApplyResult.ClampedToDriverLimits;
        }
    }

    private static ushort[] BlendWithIdentity(ushort[] target, double weight)
    {
        var identity = Identity;
        var blended = new ushort[target.Length];
        for (var i = 0; i < target.Length; i++)
        {
            var value = identity[i] + ((target[i] - identity[i]) * weight);
            blended[i] = (ushort)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 65535);
        }

        return blended;
    }

    /// <summary>Restores the identity ramp on one monitor (no adjustment).</summary>
    public static void ApplyNeutral(string gdiDeviceName) => ApplyRamp(gdiDeviceName, Identity);

    private static ushort[] Identity => _identity ??= GammaRampBuilder.BuildIdentity();

    private static void ApplyRamp(string gdiDeviceName, ushort[] ramp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gdiDeviceName);
        ArgumentNullException.ThrowIfNull(ramp);

        if (ramp.Length != GammaRampBuilder.TotalEntries)
        {
            throw new ArgumentException($"La rampe doit contenir {GammaRampBuilder.TotalEntries} entrées.", nameof(ramp));
        }

        var hdc = User32Native.CreateDC("DISPLAY", gdiDeviceName, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Impossible d'ouvrir {gdiDeviceName}.");
        }

        // SetDeviceGammaRamp reads a flat array of three 256-entry WORD ramps;
        // pinning the managed array avoids an intermediate unmanaged copy.
        var handle = GCHandle.Alloc(ramp, GCHandleType.Pinned);
        try
        {
            if (!User32Native.SetDeviceGammaRamp(hdc, handle.AddrOfPinnedObject()))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"SetDeviceGammaRamp a échoué sur {gdiDeviceName}.");
            }
        }
        finally
        {
            handle.Free();
            User32Native.DeleteDC(hdc);
        }
    }
}
