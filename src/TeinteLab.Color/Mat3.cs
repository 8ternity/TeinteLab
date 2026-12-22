namespace TeinteLab.Color;

/// <summary>
/// A 3x3 matrix in row-major order. Multiplication follows the usual
/// column-vector convention: <c>(A * B) * v == A * (B * v)</c>.
/// </summary>
public readonly record struct Mat3(
    double M00, double M01, double M02,
    double M10, double M11, double M12,
    double M20, double M21, double M22)
{
    public static Mat3 Zero => default;

    public static Mat3 Identity => new(
        1, 0, 0,
        0, 1, 0,
        0, 0, 1);

    public static Mat3 Diagonal(double x, double y, double z) => new(
        x, 0, 0,
        0, y, 0,
        0, 0, z);

    public static Mat3 FromRows(Vec3 row0, Vec3 row1, Vec3 row2) => new(
        row0.X, row0.Y, row0.Z,
        row1.X, row1.Y, row1.Z,
        row2.X, row2.Y, row2.Z);

    public static Mat3 FromColumns(Vec3 column0, Vec3 column1, Vec3 column2) => new(
        column0.X, column1.X, column2.X,
        column0.Y, column1.Y, column2.Y,
        column0.Z, column1.Z, column2.Z);

    public Vec3 Row(int index) => index switch
    {
        0 => new(M00, M01, M02),
        1 => new(M10, M11, M12),
        2 => new(M20, M21, M22),
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    public Vec3 Column(int index) => index switch
    {
        0 => new(M00, M10, M20),
        1 => new(M01, M11, M21),
        2 => new(M02, M12, M22),
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    public double Determinant =>
        (M00 * ((M11 * M22) - (M12 * M21)))
        - (M01 * ((M10 * M22) - (M12 * M20)))
        + (M02 * ((M10 * M21) - (M11 * M20)));

    public Mat3 Transpose => new(
        M00, M10, M20,
        M01, M11, M21,
        M02, M12, M22);

    public Mat3 Inverse
    {
        get
        {
            var determinant = Determinant;
            if (Math.Abs(determinant) < 1e-15)
            {
                throw new InvalidOperationException("Matrix is singular and cannot be inverted.");
            }

            var inverseDeterminant = 1.0 / determinant;
            return new Mat3(
                ((M11 * M22) - (M12 * M21)) * inverseDeterminant,
                ((M02 * M21) - (M01 * M22)) * inverseDeterminant,
                ((M01 * M12) - (M02 * M11)) * inverseDeterminant,
                ((M12 * M20) - (M10 * M22)) * inverseDeterminant,
                ((M00 * M22) - (M02 * M20)) * inverseDeterminant,
                ((M02 * M10) - (M00 * M12)) * inverseDeterminant,
                ((M10 * M21) - (M11 * M20)) * inverseDeterminant,
                ((M01 * M20) - (M00 * M21)) * inverseDeterminant,
                ((M00 * M11) - (M01 * M10)) * inverseDeterminant);
        }
    }

    public Vec3 Multiply(Vec3 vector) => new(
        (M00 * vector.X) + (M01 * vector.Y) + (M02 * vector.Z),
        (M10 * vector.X) + (M11 * vector.Y) + (M12 * vector.Z),
        (M20 * vector.X) + (M21 * vector.Y) + (M22 * vector.Z));

    public static Vec3 operator *(Mat3 matrix, Vec3 vector) => matrix.Multiply(vector);

    public static Mat3 operator +(Mat3 left, Mat3 right) => new(
        left.M00 + right.M00, left.M01 + right.M01, left.M02 + right.M02,
        left.M10 + right.M10, left.M11 + right.M11, left.M12 + right.M12,
        left.M20 + right.M20, left.M21 + right.M21, left.M22 + right.M22);

    public static Mat3 operator -(Mat3 left, Mat3 right) => new(
        left.M00 - right.M00, left.M01 - right.M01, left.M02 - right.M02,
        left.M10 - right.M10, left.M11 - right.M11, left.M12 - right.M12,
        left.M20 - right.M20, left.M21 - right.M21, left.M22 - right.M22);

    public static Mat3 operator *(Mat3 left, Mat3 right) => new(
        (left.M00 * right.M00) + (left.M01 * right.M10) + (left.M02 * right.M20),
        (left.M00 * right.M01) + (left.M01 * right.M11) + (left.M02 * right.M21),
        (left.M00 * right.M02) + (left.M01 * right.M12) + (left.M02 * right.M22),

        (left.M10 * right.M00) + (left.M11 * right.M10) + (left.M12 * right.M20),
        (left.M10 * right.M01) + (left.M11 * right.M11) + (left.M12 * right.M21),
        (left.M10 * right.M02) + (left.M11 * right.M12) + (left.M12 * right.M22),

        (left.M20 * right.M00) + (left.M21 * right.M10) + (left.M22 * right.M20),
        (left.M20 * right.M01) + (left.M21 * right.M11) + (left.M22 * right.M21),
        (left.M20 * right.M02) + (left.M21 * right.M12) + (left.M22 * right.M22));

    public Mat3 Scaled(double scalar) => new(
        M00 * scalar, M01 * scalar, M02 * scalar,
        M10 * scalar, M11 * scalar, M12 * scalar,
        M20 * scalar, M21 * scalar, M22 * scalar);

    public bool IsFinite =>
        double.IsFinite(M00) && double.IsFinite(M01) && double.IsFinite(M02)
        && double.IsFinite(M10) && double.IsFinite(M11) && double.IsFinite(M12)
        && double.IsFinite(M20) && double.IsFinite(M21) && double.IsFinite(M22);

    public bool IsApproximatelyEqual(Mat3 other, double tolerance = 1e-12) =>
        Math.Abs(M00 - other.M00) <= tolerance
        && Math.Abs(M01 - other.M01) <= tolerance
        && Math.Abs(M02 - other.M02) <= tolerance
        && Math.Abs(M10 - other.M10) <= tolerance
        && Math.Abs(M11 - other.M11) <= tolerance
        && Math.Abs(M12 - other.M12) <= tolerance
        && Math.Abs(M20 - other.M20) <= tolerance
        && Math.Abs(M21 - other.M21) <= tolerance
        && Math.Abs(M22 - other.M22) <= tolerance;

    public override string ToString() =>
        $"[{M00:0.########}, {M01:0.########}, {M02:0.########}; "
        + $"{M10:0.########}, {M11:0.########}, {M12:0.########}; "
        + $"{M20:0.########}, {M21:0.########}, {M22:0.########}]";
}
