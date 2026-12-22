namespace TeinteLab.Color;

/// <summary>
/// Per-hue-range adjustments. These are applied by the active filter (Oklch), not by
/// the ICC profile, so they are not part of the matrix or the 1D curves.
/// </summary>
public readonly record struct ColorRangeAdjustment(
    double HueDegrees = 0.0,
    double Saturation = 0.0,
    double Luminance = 0.0)
{
    public static ColorRangeAdjustment Neutral => default;

    public bool IsNeutral =>
        Math.Abs(HueDegrees) < 1e-12
        && Math.Abs(Saturation) < 1e-12
        && Math.Abs(Luminance) < 1e-12;

    public ColorRangeAdjustment Clamped() => new(
        Math.Clamp(HueDegrees, -30.0, 30.0),
        Math.Clamp(Saturation, -100.0, 100.0),
        Math.Clamp(Luminance, -50.0, 50.0));
}
