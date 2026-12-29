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
    /// Builds the R, G and B ramps for a display with no active correction. For
    /// greys the result matches the ICC path: matrix in linear light, sRGB
    /// encoding, then the tone curve. A per-channel ramp cannot mix channels, so
    /// saturation and hue changes on coloured pixels only show once saved.
    /// </summary>
    public static ushort[] Build(AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var ramp = new ushort[TotalEntries];
        var responses = BuildGreyResponses(settings);

        for (var channel = 0; channel < 3; channel++)
        {
            for (var i = 0; i < EntriesPerChannel; i++)
            {
                var input = i / (double)(EntriesPerChannel - 1);
                ramp[(channel * EntriesPerChannel) + i] = ToRampValue(Sample(responses[channel], input));
            }
        }

        return ramp;
    }

    /// <summary>
    /// Builds the ramps that turn the look of an ICC profile already applied by
    /// Windows (<paramref name="applied"/>) into the look of
    /// <paramref name="settings"/>. The gamma ramp runs after the profile, so
    /// each entry undoes the applied response before applying the new one.
    /// Equal settings give the identity ramp: nothing is applied twice.
    /// </summary>
    public static ushort[] BuildRelative(AdjustmentSettings settings, AdjustmentSettings applied)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(applied);

        if (AdjustmentSettings.ValuesEqual(settings.Clamped(), applied.Clamped()))
        {
            return BuildIdentity();
        }

        var ramp = new ushort[TotalEntries];
        var targets = BuildGreyResponses(settings);
        var sources = BuildGreyResponses(applied);

        for (var channel = 0; channel < 3; channel++)
        {
            var target = targets[channel];
            var source = sources[channel];

            for (var i = 0; i < EntriesPerChannel; i++)
            {
                var level = i / (double)(EntriesPerChannel - 1);

                // Greys never reach levels outside the applied response's range.
                // Shift those by the offset at the nearest end so the ramp stays
                // continuous and monotonic.
                var value = level <= source[0]
                    ? level + target[0] - source[0]
                    : level >= source[^1]
                        ? level + target[^1] - source[^1]
                        : Sample(target, Invert(source, level));

                ramp[(channel * EntriesPerChannel) + i] = ToRampValue(value);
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

    /// <summary>
    /// Response of each channel to a grey input, as non-decreasing encoded LUTs.
    /// </summary>
    private static double[][] BuildGreyResponses(AdjustmentSettings settings)
    {
        var clamped = settings.Clamped();
        var tone = CurveBuilder.BuildLut(clamped);

        // A grey input scales white, so the matrix reduces to one linear-light
        // gain per channel: its row sums, not its diagonal.
        var white = MatrixBuilder.BuildRgbMatrix(clamped) * Vec3.One;

        var responses = new double[3][];
        for (var channel = 0; channel < 3; channel++)
        {
            var response = new double[tone.Length];
            for (var i = 0; i < response.Length; i++)
            {
                var linear = TransferFunctions.SrgbToLinear(i / (double)(response.Length - 1));
                response[i] = Sample(tone, TransferFunctions.LinearToSrgb(linear * white[channel]));
            }

            responses[channel] = response;
        }

        return responses;
    }

    private static double Sample(double[] lut, double input)
    {
        var position = Math.Clamp(input, 0.0, 1.0) * (lut.Length - 1);
        var index = Math.Min((int)position, lut.Length - 2);
        return lut[index] + ((position - index) * (lut[index + 1] - lut[index]));
    }

    /// <summary>Input at which a non-decreasing LUT reaches a level strictly inside its range.</summary>
    private static double Invert(double[] lut, double level)
    {
        var low = 0;
        var high = lut.Length - 1;
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            if (lut[middle] <= level)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        var fraction = (level - lut[low]) / (lut[high] - lut[low]);
        return (low + fraction) / (lut.Length - 1);
    }

    private static ushort ToRampValue(double encoded) =>
        (ushort)Math.Round(Math.Clamp(encoded, 0.0, 1.0) * 65535.0, MidpointRounding.AwayFromZero);
}
