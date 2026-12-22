using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class CurveBuilderTests
{
    [Fact]
    public void NeutralSettingsProduceIdentityCurve()
    {
        var lut = CurveBuilder.BuildLut(AdjustmentSettings.Neutral, 257);

        for (var i = 0; i < lut.Length; i++)
        {
            Assert.Equal(i / 256.0, lut[i], 12);
        }
    }

    [Fact]
    public void BlackAndWhiteLevelsSetTheEndpoints()
    {
        var settings = AdjustmentSettings.Neutral with
        {
            BlackLevel = 0.05,
            WhiteLevel = 0.95,
        };

        var lut = CurveBuilder.BuildLut(settings, 1024);

        Assert.Equal(0.05, lut[0], 12);
        Assert.Equal(0.95, lut[^1], 12);
    }

    [Fact]
    public void GammaAboveReferenceDarkensMidtones()
    {
        var settings = AdjustmentSettings.Neutral with { Gamma = 2.6 };

        var midtone = CurveBuilder.Evaluate(0.5, settings);

        Assert.True(midtone < 0.5);
    }

    [Fact]
    public void ContrastDoesNotMoveMidGrey()
    {
        var settings = AdjustmentSettings.Neutral with { Contrast = 0.5 };

        Assert.Equal(0.5, CurveBuilder.Evaluate(0.5, settings), 12);
    }

    [Fact]
    public void CurvesStayMonotonicAtDocumentedExtremes()
    {
        // The UI exposes tone controls as -100 %..+100 % (model -1..+1) and
        // gamma 1.0..3.5; the curve must stay monotonic at those extremes.
        var settings = new AdjustmentSettings
        {
            Brightness = 1.0,
            Contrast = 1.0,
            Shadows = 1.0,
            Highlights = 1.0,
            BlackLevel = 0.10,
            WhiteLevel = 0.90,
            Gamma = 3.5,
        };

        AssertMonotonic(CurveBuilder.BuildLut(settings, 4096));

        settings = settings with
        {
            Brightness = -1.0,
            Contrast = -1.0,
            Shadows = -1.0,
            Highlights = -1.0,
            Gamma = 1.0,
        };

        AssertMonotonic(CurveBuilder.BuildLut(settings, 4096));
    }

    [Fact]
    public void BuildRgbLutsReturnsThreeChannels()
    {
        var luts = CurveBuilder.BuildRgbLuts(AdjustmentSettings.Neutral, 65);

        Assert.Equal(3, luts.Length);
        Assert.All(luts, channel => Assert.Equal(65, channel.Length));
    }

    private static void AssertMonotonic(double[] values)
    {
        for (var i = 1; i < values.Length; i++)
        {
            Assert.True(values[i] >= values[i - 1], $"Curve decreased at index {i}.");
        }
    }
}
