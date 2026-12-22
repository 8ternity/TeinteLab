namespace TeinteLab.Color;

/// <summary>
/// Correlated color temperature to chromaticity conversion.
/// Uses the CIE daylight locus approximation (4000 K to 25000 K) and a
/// simple offset along the CIE 1960 uv isotherm for green/magenta tint.
/// </summary>
public static class WhitePoint
{
    /// <summary>Maximum absolute tint offset in CIE 1960 uv units.</summary>
    public const double MaximumTintOffset = 0.02;

    /// <summary>
    /// Returns the daylight-locus chromaticity for a color temperature, optionally
    /// shifted along the green/magenta direction. A positive tint moves toward green.
    /// </summary>
    public static Chromaticity FromCct(double kelvin, double tint = 0.0)
    {
        if (!double.IsFinite(kelvin) || kelvin <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(kelvin));
        }

        var temperature = Math.Clamp(kelvin, 4000.0, 25000.0);
        var temperatureSquared = temperature * temperature;
        var temperatureCubed = temperatureSquared * temperature;

        var x = temperature <= 7000.0
            ? (-4.6070e9 / temperatureCubed) + (2.9678e6 / temperatureSquared) + (0.09911e3 / temperature) + 0.244063
            : (-2.0064e9 / temperatureCubed) + (1.9018e6 / temperatureSquared) + (0.24748e3 / temperature) + 0.237040;

        var y = (-3.000 * x * x) + (2.870 * x) - 0.275;

        if (tint == 0.0)
        {
            return new Chromaticity(x, y);
        }

        return ApplyTint(new Chromaticity(x, y), tint);
    }

    /// <summary>
    /// Shifts a chromaticity along the CIE 1960 uv green/magenta direction.
    /// Tint is expressed on the same -100..+100 scale as the user interface.
    /// </summary>
    public static Chromaticity ApplyTint(Chromaticity chromaticity, double tint)
    {
        var clampedTint = Math.Clamp(tint, -100.0, 100.0);

        var denominator = (-2.0 * chromaticity.X) + (12.0 * chromaticity.Y) + 3.0;
        if (Math.Abs(denominator) < 1e-15)
        {
            throw new ArgumentOutOfRangeException(nameof(chromaticity));
        }

        var u = 4.0 * chromaticity.X / denominator;
        var v = 6.0 * chromaticity.Y / denominator;

        v += clampedTint / 100.0 * MaximumTintOffset;

        var inverseDenominator = (2.0 * u) - (8.0 * v) + 4.0;
        if (Math.Abs(inverseDenominator) < 1e-15)
        {
            throw new ArgumentOutOfRangeException(nameof(tint));
        }

        return new Chromaticity(
            3.0 * u / inverseDenominator,
            2.0 * v / inverseDenominator);
    }
}
