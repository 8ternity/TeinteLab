using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class MatrixBuilderTests
{
    [Fact]
    public void NeutralSettingsProduceIdentityRgbMatrix()
    {
        var matrix = MatrixBuilder.BuildRgbMatrix(AdjustmentSettings.Neutral);

        Assert.True(matrix.IsApproximatelyEqual(Mat3.Identity, 1e-15));
    }

    [Fact]
    public void NeutralSettingsProduceIdentityMhc2Matrix()
    {
        var matrix = MatrixBuilder.BuildMhc2Matrix(AdjustmentSettings.Neutral);

        Assert.True(matrix.IsApproximatelyEqual(Mat3.Identity, 1e-15));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public void SaturationPreservesWhite(double saturation)
    {
        var matrix = MatrixBuilder.BuildSaturationMatrix(saturation);
        var white = matrix * Vec3.One;

        Assert.True(white.IsApproximatelyEqual(Vec3.One, 1e-12));
    }

    [Theory]
    [InlineData(-90.0)]
    [InlineData(0.0)]
    [InlineData(45.0)]
    [InlineData(180.0)]
    public void HueRotationPreservesWhite(double degrees)
    {
        var matrix = MatrixBuilder.BuildHueRotation(degrees);
        var white = matrix * Vec3.One;

        Assert.True(white.IsApproximatelyEqual(Vec3.One, 1e-12));
    }

    [Fact]
    public void GainsAreAppliedPerChannel()
    {
        var settings = AdjustmentSettings.Neutral with
        {
            GainR = 0.90,
            GainG = 0.95,
            GainB = 1.0,
        };

        var white = MatrixBuilder.BuildRgbMatrix(settings) * Vec3.One;

        Assert.True(white.IsApproximatelyEqual(new Vec3(0.90, 0.95, 1.0), 1e-12));
    }

    [Fact]
    public void TemperatureAdaptationMapsWhiteChromaticity()
    {
        var settings = AdjustmentSettings.Neutral with { TemperatureKelvin = 4000.0 };
        var matrix = MatrixBuilder.BuildRgbMatrix(settings);

        var rgbWhite = matrix * Vec3.One;
        var xyzWhite = Colorimetry.RgbToXyz(RgbPrimaries.Srgb) * rgbWhite;
        var expected = WhitePoint.FromCct(4000.0);

        Assert.True(Chromaticity.FromXyz(xyzWhite).IsApproximatelyEqual(expected, 1e-6));
    }

    [Fact]
    public void WhiteHeadroomScalingKeepsChannelsAtOrBelowOne()
    {
        var settings = AdjustmentSettings.Neutral with
        {
            TemperatureKelvin = 4000.0,
            GainR = 1.0,
        };

        var white = MatrixBuilder.BuildRgbMatrix(settings) * Vec3.One;

        Assert.InRange(white.MaxComponent, 0.0, 1.0 + 1e-12);
        Assert.True(white.MinComponent >= 0.0);
    }

    [Fact]
    public void SaturationMhc2MatrixPreservesD65()
    {
        var settings = AdjustmentSettings.Neutral with { Saturation = 1.4 };
        var matrix = MatrixBuilder.BuildMhc2Matrix(settings);
        var srgbWhite = Colorimetry.RgbToXyz(RgbPrimaries.Srgb) * Vec3.One;
        var mapped = matrix * srgbWhite;

        Assert.True(mapped.IsApproximatelyEqual(srgbWhite, 1e-12));
    }
}
