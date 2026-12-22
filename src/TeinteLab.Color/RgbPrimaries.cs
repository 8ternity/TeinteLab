namespace TeinteLab.Color;

/// <summary>
/// An RGB color space defined by its red, green, blue, and white chromaticities.
/// </summary>
public sealed record RgbPrimaries(
    Chromaticity Red,
    Chromaticity Green,
    Chromaticity Blue,
    Chromaticity White)
{
    /// <summary>sRGB / BT.709 primaries with a D65 white point.</summary>
    public static RgbPrimaries Srgb { get; } = new(
        new Chromaticity(0.6400, 0.3300),
        new Chromaticity(0.3000, 0.6000),
        new Chromaticity(0.1500, 0.0600),
        new Chromaticity(0.3127, 0.3290));

    /// <summary>Display P3 primaries with a D65 white point.</summary>
    public static RgbPrimaries DisplayP3 { get; } = new(
        new Chromaticity(0.6800, 0.3200),
        new Chromaticity(0.2650, 0.6900),
        new Chromaticity(0.1500, 0.0600),
        new Chromaticity(0.3127, 0.3290));

    /// <summary>BT.2020 primaries with a D65 white point.</summary>
    public static RgbPrimaries Rec2020 { get; } = new(
        new Chromaticity(0.7080, 0.2920),
        new Chromaticity(0.1700, 0.7970),
        new Chromaticity(0.1310, 0.0460),
        new Chromaticity(0.3127, 0.3290));
}
