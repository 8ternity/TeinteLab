namespace TeinteLab.Color;

/// <summary>
/// A three-component vector used for both RGB and CIE XYZ values.
/// Components are intentionally unitless: callers decide whether they are
/// linear light, encoded values, or tristimulus values.
/// </summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 Zero => new(0, 0, 0);

    public static Vec3 One => new(1, 1, 1);

    public double this[int index] => index switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    public double MaxComponent => Math.Max(X, Math.Max(Y, Z));

    public double MinComponent => Math.Min(X, Math.Min(Y, Z));

    public double Sum => X + Y + Z;

    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Vec3 operator -(Vec3 value) => new(-value.X, -value.Y, -value.Z);

    public static Vec3 operator *(Vec3 value, double scalar) => new(value.X * scalar, value.Y * scalar, value.Z * scalar);

    public static Vec3 operator *(double scalar, Vec3 value) => value * scalar;

    public static Vec3 operator /(Vec3 value, double scalar) => new(value.X / scalar, value.Y / scalar, value.Z / scalar);

    public double Dot(Vec3 other) => (X * other.X) + (Y * other.Y) + (Z * other.Z);

    public Vec3 Clamp(double minimum, double maximum) => new(
        Math.Clamp(X, minimum, maximum),
        Math.Clamp(Y, minimum, maximum),
        Math.Clamp(Z, minimum, maximum));

    public bool IsApproximatelyEqual(Vec3 other, double tolerance = 1e-12) =>
        Math.Abs(X - other.X) <= tolerance
        && Math.Abs(Y - other.Y) <= tolerance
        && Math.Abs(Z - other.Z) <= tolerance;

    public override string ToString() => $"({X:0.########}, {Y:0.########}, {Z:0.########})";
}
