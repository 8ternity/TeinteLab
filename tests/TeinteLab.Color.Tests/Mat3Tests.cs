using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class Mat3Tests
{
    [Fact]
    public void InverseTimesMatrixIsIdentity()
    {
        var matrix = new Mat3(
            0.4, 0.2, 0.1,
            0.3, 0.7, 0.2,
            0.1, 0.1, 0.6);

        var product = matrix * matrix.Inverse;

        Assert.True(product.IsApproximatelyEqual(Mat3.Identity, 1e-12));
    }

    [Fact]
    public void MultiplicationIsAssociativeAndColumnVectorOrdered()
    {
        var a = new Mat3(
            1, 2, 3,
            4, 5, 6,
            7, 8, 10);
        var b = new Mat3(
            2, 0, 1,
            1, 3, 0,
            0, 1, 2);
        var vector = new Vec3(0.25, 0.5, 0.75);

        var left = (a * b) * vector;
        var right = a * (b * vector);

        Assert.True(left.IsApproximatelyEqual(right, 1e-12));
    }

    [Fact]
    public void DeterminantMatchesKnownValue()
    {
        var matrix = new Mat3(
            2, -3, 1,
            2, 0, -1,
            1, 4, 5);

        Assert.Equal(49.0, matrix.Determinant, 12);
    }

    [Fact]
    public void SingularMatrixInverseThrows()
    {
        var matrix = new Mat3(
            1, 2, 3,
            2, 4, 6,
            1, 1, 1);

        Assert.Throws<InvalidOperationException>(() => _ = matrix.Inverse);
    }
}
