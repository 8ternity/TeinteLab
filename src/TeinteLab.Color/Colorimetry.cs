namespace TeinteLab.Color;

/// <summary>
/// Standard colorimetry helpers: RGB/XYZ conversion and Bradford chromatic adaptation.
/// </summary>
public static class Colorimetry
{
    /// <summary>CIE XYZ of the ICC profile connection space white point (D50).</summary>
    public static Vec3 D50 { get; } = new(0.96422, 1.0, 0.82521);

    /// <summary>CIE XYZ of the sRGB white point (D65).</summary>
    public static Vec3 D65 { get; } = new(0.95047, 1.0, 1.08883);

    /// <summary>
    /// Builds the matrix that converts linear RGB values in the given space to CIE XYZ.
    /// </summary>
    public static Mat3 RgbToXyz(RgbPrimaries primaries)
    {
        ArgumentNullException.ThrowIfNull(primaries);

        var red = primaries.Red.ToXyz();
        var green = primaries.Green.ToXyz();
        var blue = primaries.Blue.ToXyz();
        var white = primaries.White.ToXyz();

        var primaryMatrix = Mat3.FromColumns(red, green, blue);
        var scale = primaryMatrix.Inverse * white;

        return Mat3.FromColumns(red * scale.X, green * scale.Y, blue * scale.Z);
    }

    /// <summary>
    /// Builds the matrix that converts CIE XYZ values to linear RGB in the given space.
    /// </summary>
    public static Mat3 XyzToRgb(RgbPrimaries primaries) => RgbToXyz(primaries).Inverse;

    /// <summary>
    /// Bradford chromatic adaptation matrix from one white point to another.
    /// </summary>
    public static Mat3 Bradford(Vec3 sourceWhite, Vec3 targetWhite)
    {
        var bradford = new Mat3(
            0.8951, 0.2664, -0.1614,
            -0.7502, 1.7135, 0.0367,
            0.0389, -0.0685, 1.0296);

        var coneSource = bradford * sourceWhite;
        var coneTarget = bradford * targetWhite;

        if (Math.Abs(coneSource.X) < 1e-15
            || Math.Abs(coneSource.Y) < 1e-15
            || Math.Abs(coneSource.Z) < 1e-15)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceWhite), "Source white point is degenerate.");
        }

        var scale = Mat3.Diagonal(
            coneTarget.X / coneSource.X,
            coneTarget.Y / coneSource.Y,
            coneTarget.Z / coneSource.Z);

        return bradford.Inverse * scale * bradford;
    }

    /// <summary>
    /// Adapts a device RGB-to-XYZ matrix to the ICC profile connection space (D50).
    /// The resulting columns are suitable for the rXYZ, gXYZ, and bXYZ tags.
    /// </summary>
    public static Mat3 RgbToPcsD50(RgbPrimaries primaries)
    {
        ArgumentNullException.ThrowIfNull(primaries);

        var deviceToXyz = RgbToXyz(primaries);
        var adaptation = Bradford(primaries.White.ToXyz(), D50);
        return adaptation * deviceToXyz;
    }

    /// <summary>
    /// Relative luminance coefficients for linear sRGB (BT.709).
    /// </summary>
    public static Vec3 SrgbLuminanceWeights { get; } = new(0.2126, 0.7152, 0.0722);
}
