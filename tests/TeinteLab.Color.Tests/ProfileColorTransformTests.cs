using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class ProfileColorTransformTests
{
    [Fact]
    public void NeutralSettingsLeaveColorsUnchanged()
    {
        var transform = new ProfileColorTransform(AdjustmentSettings.Neutral);

        foreach (var (r, g, b) in new (byte, byte, byte)[] { (255, 0, 0), (0, 128, 255), (128, 128, 128), (255, 255, 255), (0, 0, 0) })
        {
            var (ar, ag, ab) = transform.Apply(r, g, b);
            Assert.InRange(ar, (byte)Math.Max(0, r - 1), (byte)Math.Min(255, r + 1));
            Assert.InRange(ag, (byte)Math.Max(0, g - 1), (byte)Math.Min(255, g + 1));
            Assert.InRange(ab, (byte)Math.Max(0, b - 1), (byte)Math.Min(255, b + 1));
        }
    }

    [Fact]
    public void PositiveBrightnessLiftsMidtones()
    {
        var neutral = new ProfileColorTransform(AdjustmentSettings.Neutral);
        var bright = new ProfileColorTransform(AdjustmentSettings.Neutral with { Brightness = 0.5 });

        var (_, neutralG, _) = neutral.Apply(128, 128, 128);
        var (_, brightG, _) = bright.Apply(128, 128, 128);

        Assert.True(brightG > neutralG);
    }

    [Fact]
    public void HigherGammaDarkensMidtones()
    {
        var neutral = new ProfileColorTransform(AdjustmentSettings.Neutral);
        var dark = new ProfileColorTransform(AdjustmentSettings.Neutral with { Gamma = 2.6 });

        var (_, neutralG, _) = neutral.Apply(128, 128, 128);
        var (_, darkG, _) = dark.Apply(128, 128, 128);

        Assert.True(darkG < neutralG);
    }

    [Fact]
    public void ZeroSaturationProducesGray()
    {
        var transform = new ProfileColorTransform(AdjustmentSettings.Neutral with { Saturation = 0.0 });

        var (r, g, b) = transform.Apply(255, 0, 0);

        // A desaturated red collapses toward a neutral gray.
        Assert.True(Math.Abs(r - g) <= 2);
        Assert.True(Math.Abs(g - b) <= 2);
    }

    [Fact]
    public void WarmTemperatureShiftsWhiteTowardRed()
    {
        var neutral = new ProfileColorTransform(AdjustmentSettings.Neutral);
        var warm = new ProfileColorTransform(AdjustmentSettings.Neutral with { TemperatureKelvin = 4000.0 });

        var (neutralR, _, neutralB) = neutral.Apply(255, 255, 255);
        var (warmR, _, warmB) = warm.Apply(255, 255, 255);

        // Warm white keeps red high and pulls blue down relative to neutral.
        Assert.True(warmB < neutralB);
        Assert.True(warmR >= neutralR - 1);
    }

    [Fact]
    public void ReducedChannelGainDimsThatChannel()
    {
        var transform = new ProfileColorTransform(AdjustmentSettings.Neutral with { GainR = 0.8 });

        var (r, g, b) = transform.Apply(255, 255, 255);

        Assert.True(r < 255);
        Assert.True(g == 255);
        Assert.True(b == 255);
    }
}
