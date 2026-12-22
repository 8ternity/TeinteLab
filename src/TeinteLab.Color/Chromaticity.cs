namespace TeinteLab.Color;

/// <summary>
/// CIE 1931 xy chromaticity coordinates.
/// </summary>
public readonly record struct Chromaticity(double X, double Y)
{
    public Vec3 ToXyz(double luminance = 1.0)
    {
        if (Y <= 0)
        {
            throw new InvalidOperationException("Chromaticity y must be positive.");
        }

        return new Vec3(
            X / Y * luminance,
            luminance,
            (1.0 - X - Y) / Y * luminance);
    }

    public static Chromaticity FromXyz(Vec3 xyz)
    {
        var sum = xyz.Sum;
        if (sum <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(xyz), "XYZ values must have a positive sum.");
        }

        return new Chromaticity(xyz.X / sum, xyz.Y / sum);
    }

    public bool IsApproximatelyEqual(Chromaticity other, double tolerance = 1e-9) =>
        Math.Abs(X - other.X) <= tolerance && Math.Abs(Y - other.Y) <= tolerance;
}
