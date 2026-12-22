namespace TeinteLab.Color;

/// <summary>
/// Builds the 1D tone curves that are written to the MHC2 regamma LUT.
/// Inputs and outputs are encoded values in [0, 1], in the display wire space.
/// </summary>
public static class CurveBuilder
{
    /// <summary>Default number of entries in the generated curve.</summary>
    public const int DefaultEntryCount = 4096;

    /// <summary>
    /// Applies the tone chain from the plan, in order:
    /// gamma, contrast, shadows, highlights, brightness, black/white levels.
    /// </summary>
    public static double Evaluate(double encoded, AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var x = Math.Clamp(encoded, 0.0, 1.0);

        // 1. Gamma, relative to the 2.2 reference.
        x = Math.Pow(x, settings.Gamma / 2.2);

        // 2. Contrast around mid-grey.
        x += settings.Contrast * x * (1.0 - x) * ((2.0 * x) - 1.0);

        // 3. Shadows.
        x += settings.Shadows * x * (1.0 - x) * (1.0 - x);

        // 4. Highlights.
        x += settings.Highlights * x * x * (1.0 - x);

        // 5. Midtone brightness.
        x += settings.Brightness * x * (1.0 - x);

        // 6. Black and white levels.
        x = settings.BlackLevel + (x * (settings.WhiteLevel - settings.BlackLevel));

        return Math.Clamp(x, 0.0, 1.0);
    }

    /// <summary>
    /// Builds a monotonic lookup table for one channel. The curve is sampled uniformly
    /// in the encoded input domain.
    /// </summary>
    public static double[] BuildLut(AdjustmentSettings settings, int entryCount = DefaultEntryCount)
    {
        ArgumentNullException.ThrowIfNull(settings);

        ArgumentOutOfRangeException.ThrowIfLessThan(entryCount, 2);

        var lut = new double[entryCount];
        for (var i = 0; i < entryCount; i++)
        {
            var input = i / (double)(entryCount - 1);
            lut[i] = Evaluate(input, settings);
        }

        // The documented ranges are chosen so the curve is monotonic. Enforce it
        // anyway: a non-monotonic LUT would invert tones and create visible bands.
        for (var i = 1; i < lut.Length; i++)
        {
            if (lut[i] < lut[i - 1])
            {
                lut[i] = lut[i - 1];
            }
        }

        return lut;
    }

    /// <summary>
    /// Builds the three channel LUTs. All channels currently share the same tone
    /// chain; per-channel gains are handled by the matrix.
    /// </summary>
    public static double[][] BuildRgbLuts(AdjustmentSettings settings, int entryCount = DefaultEntryCount)
    {
        var lut = BuildLut(settings, entryCount);
        return [lut, lut, lut];
    }
}
