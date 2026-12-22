namespace TeinteLab.Color;

/// <summary>
/// Single source of truth for all user adjustments.
/// Profile-layer values feed the ICC matrix and 1D curves; filter-layer values
/// are applied by the live shader only.
/// </summary>
public sealed record AdjustmentSettings
{
    /// <summary>Number of per-hue ranges exposed by the user interface.</summary>
    public const int ColorRangeCount = 8;

    public static AdjustmentSettings Neutral { get; } = new();

    // Profile layer: tone and light.
    public double Brightness { get; init; }
    public double Contrast { get; init; }
    public double Shadows { get; init; }
    public double Highlights { get; init; }
    public double BlackLevel { get; init; }
    public double WhiteLevel { get; init; } = 1.0;
    public double Gamma { get; init; } = 2.2;

    // Profile layer: color.
    public double TemperatureKelvin { get; init; } = 6500.0;
    public double Tint { get; init; }
    public double GainR { get; init; } = 1.0;
    public double GainG { get; init; } = 1.0;
    public double GainB { get; init; } = 1.0;
    public double Saturation { get; init; } = 1.0;
    public double HueRotationDegrees { get; init; }

    // Filter layer.
    public double Vibrance { get; init; }
    public double Sharpness { get; init; }
    public IReadOnlyList<ColorRangeAdjustment> ColorRanges { get; init; } =
        CreateNeutralColorRanges();

    /// <summary>True when the profile layer would produce an identity transform.</summary>
    public bool IsProfileNeutral =>
        IsNear(Brightness, 0.0)
        && IsNear(Contrast, 0.0)
        && IsNear(Shadows, 0.0)
        && IsNear(Highlights, 0.0)
        && IsNear(BlackLevel, 0.0)
        && IsNear(WhiteLevel, 1.0)
        && IsNear(Gamma, 2.2)
        && IsNear(TemperatureKelvin, 6500.0)
        && IsNear(Tint, 0.0)
        && IsNear(GainR, 1.0)
        && IsNear(GainG, 1.0)
        && IsNear(GainB, 1.0)
        && IsNear(Saturation, 1.0)
        && IsNear(HueRotationDegrees, 0.0);

    /// <summary>True when the live filter would produce no visible change.</summary>
    public bool IsFilterNeutral =>
        IsNear(Vibrance, 0.0)
        && IsNear(Sharpness, 0.0)
        && ColorRanges.All(range => range.IsNeutral);

    /// <summary>True when no layer would change the image.</summary>
    public bool IsFullyNeutral => IsProfileNeutral && IsFilterNeutral;

    /// <summary>Clamps every value to the ranges defined in the product plan.</summary>
    public AdjustmentSettings Clamped()
    {
        var ranges = new ColorRangeAdjustment[ColorRangeCount];
        for (var i = 0; i < ranges.Length; i++)
        {
            ranges[i] = (i < ColorRanges.Count ? ColorRanges[i] : ColorRangeAdjustment.Neutral).Clamped();
        }

        return this with
        {
            // Tone controls accept the full -1..+1 range, exposed in the UI as
            // -100 %..+100 %. The previous +/-0.5 cap made the sliders feel
            // weak: at +0.5 the midtone lift was only +12.5 %.
            Brightness = Math.Clamp(Brightness, -1.0, 1.0),
            Contrast = Math.Clamp(Contrast, -1.0, 1.0),
            Shadows = Math.Clamp(Shadows, -1.0, 1.0),
            Highlights = Math.Clamp(Highlights, -1.0, 1.0),
            BlackLevel = Math.Clamp(BlackLevel, 0.0, 0.10),
            WhiteLevel = Math.Clamp(WhiteLevel, 0.90, 1.0),
            Gamma = Math.Clamp(Gamma, 1.0, 3.5),
            TemperatureKelvin = Math.Clamp(TemperatureKelvin, 4000.0, 9300.0),
            Tint = Math.Clamp(Tint, -100.0, 100.0),
            GainR = Math.Clamp(GainR, 0.5, 1.0),
            GainG = Math.Clamp(GainG, 0.5, 1.0),
            GainB = Math.Clamp(GainB, 0.5, 1.0),
            Saturation = Math.Clamp(Saturation, 0.0, 2.0),
            HueRotationDegrees = Math.Clamp(HueRotationDegrees, -180.0, 180.0),
            Vibrance = Math.Clamp(Vibrance, -100.0, 100.0),
            Sharpness = Math.Clamp(Sharpness, 0.0, 100.0),
            ColorRanges = ranges,
        };
    }

    private static ColorRangeAdjustment[] CreateNeutralColorRanges()
    {
        var ranges = new ColorRangeAdjustment[ColorRangeCount];
        Array.Fill(ranges, ColorRangeAdjustment.Neutral);
        return ranges;
    }

    private static bool IsNear(double value, double expected) => Math.Abs(value - expected) < 1e-12;

    /// <summary>
    /// Compares two settings value-by-value, including the per-hue ranges.
    /// Record equality cannot be used here: <see cref="ColorRanges"/> is a
    /// list, so two otherwise identical instances compare by reference.
    /// </summary>
    public static bool ValuesEqual(AdjustmentSettings? left, AdjustmentSettings? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return IsNear(left.Brightness, right.Brightness)
            && IsNear(left.Contrast, right.Contrast)
            && IsNear(left.Shadows, right.Shadows)
            && IsNear(left.Highlights, right.Highlights)
            && IsNear(left.BlackLevel, right.BlackLevel)
            && IsNear(left.WhiteLevel, right.WhiteLevel)
            && IsNear(left.Gamma, right.Gamma)
            && IsNear(left.TemperatureKelvin, right.TemperatureKelvin)
            && IsNear(left.Tint, right.Tint)
            && IsNear(left.GainR, right.GainR)
            && IsNear(left.GainG, right.GainG)
            && IsNear(left.GainB, right.GainB)
            && IsNear(left.Saturation, right.Saturation)
            && IsNear(left.HueRotationDegrees, right.HueRotationDegrees)
            && IsNear(left.Vibrance, right.Vibrance)
            && IsNear(left.Sharpness, right.Sharpness)
            && left.ColorRanges.Count == right.ColorRanges.Count
            && left.ColorRanges.Zip(right.ColorRanges)
                .All(pair => pair.First.Equals(pair.Second));
    }
}
