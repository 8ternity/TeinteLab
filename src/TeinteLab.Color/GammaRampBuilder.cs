namespace TeinteLab.Color;

/// <summary>
/// Converts user adjustments into the three 256-entry gamma ramps consumed by
/// SetDeviceGammaRamp, so profile-layer adjustments can be previewed live on the
/// physical display while the user drags the sliders.
/// </summary>
public static class GammaRampBuilder
{
    /// <summary>
    /// Number of entries per channel. SetDeviceGammaRamp always reads three
    /// contiguous 256-entry WORD tables; larger per-channel tables make Windows
    /// read overlapping slices and reject the whole ramp.
    /// </summary>
    public const int EntriesPerChannel = 256;

    /// <summary>Total number of ushort entries: three contiguous channel ramps (R, G, B).</summary>
    public const int TotalEntries = EntriesPerChannel * 3;

    /// <summary>
    /// Builds the R, G and B ramps. The shared tone curve carries brightness,
    /// contrast, shadows, highlights, gamma and black/white levels; the diagonal of
    /// the profile matrix approximates temperature, tint and per-channel gains.
    /// </summary>
    public static ushort[] Build(AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var clamped = settings.Clamped();
        var tone = CurveBuilder.BuildLut(clamped, EntriesPerChannel);

        // A 1D per-channel gamma ramp cannot mix channels, so cross-channel
        // saturation and hue rotation belong to the ICC 3x3 matrix/live shader
        // only; feeding them into the diagonal would tint greys green and drop
        // blue below the driver floor.
        var matrix = MatrixBuilder.BuildRgbMatrix(
            clamped with { Saturation = 1.0, HueRotationDegrees = 0.0 });

        var gains = new[] { matrix.M00, matrix.M11, matrix.M22 };
        var ramp = new ushort[TotalEntries];

        for (var channel = 0; channel < 3; channel++)
        {
            var gain = Math.Clamp(gains[channel], 0.0, 4.0);

            for (var i = 0; i < EntriesPerChannel; i++)
            {
                var input = i / (double)(EntriesPerChannel - 1);
                var scaled = Math.Clamp(input * gain, 0.0, 1.0);
                var index = (int)Math.Round(scaled * (EntriesPerChannel - 1), MidpointRounding.AwayFromZero);
                index = Math.Clamp(index, 0, EntriesPerChannel - 1);

                ramp[(channel * EntriesPerChannel) + i] = ToRampValue(tone[index]);
            }
        }

        return ramp;
    }

    /// <summary>Builds the identity ramp: input values pass through unchanged.</summary>
    public static ushort[] BuildIdentity()
    {
        var ramp = new ushort[TotalEntries];

        for (var channel = 0; channel < 3; channel++)
        {
            for (var i = 0; i < EntriesPerChannel; i++)
            {
                ramp[(channel * EntriesPerChannel) + i] = ToRampValue(i / (double)(EntriesPerChannel - 1));
            }
        }

        return ramp;
    }

    private static ushort ToRampValue(double encoded) =>
        (ushort)Math.Round(Math.Clamp(encoded, 0.0, 1.0) * 65535.0, MidpointRounding.AwayFromZero);
}
