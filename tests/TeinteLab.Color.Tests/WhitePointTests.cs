using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class WhitePointTests
{
    [Theory]
    [InlineData(6500.0, 0.3127, 0.3290)]
    [InlineData(5000.0, 0.3457, 0.3585)]
    [InlineData(4000.0, 0.3823, 0.3837)]
    public void DaylightLocusMatchesKnownPoints(double kelvin, double expectedX, double expectedY)
    {
        var chromaticity = WhitePoint.FromCct(kelvin);

        Assert.InRange(chromaticity.X, expectedX - 0.001, expectedX + 0.001);
        Assert.InRange(chromaticity.Y, expectedY - 0.001, expectedY + 0.001);
    }

    [Fact]
    public void PositiveTintMovesTowardGreen()
    {
        var neutral = WhitePoint.FromCct(6500.0);
        var green = WhitePoint.FromCct(6500.0, 50.0);
        var magenta = WhitePoint.FromCct(6500.0, -50.0);

        Assert.True(green.Y > neutral.Y);
        Assert.True(magenta.Y < neutral.Y);
    }

    [Fact]
    public void TintIsClampedToTheDocumentedRange()
    {
        var maximum = WhitePoint.FromCct(6500.0, 100.0);
        var beyond = WhitePoint.FromCct(6500.0, 500.0);

        Assert.True(maximum.IsApproximatelyEqual(beyond, 1e-12));
    }
}
