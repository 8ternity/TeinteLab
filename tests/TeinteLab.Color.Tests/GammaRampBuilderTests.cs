using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class GammaRampBuilderTests
{
    [Fact]
    public void NeutralSettingsMatchTheIdentityRamp()
    {
        var ramp = GammaRampBuilder.Build(AdjustmentSettings.Neutral);
        var identity = GammaRampBuilder.BuildIdentity();

        Assert.Equal(identity.Length, ramp.Length);
        for (var i = 0; i < ramp.Length; i++)
        {
            Assert.InRange(ramp[i], Math.Max(0, identity[i] - 1), identity[i] + 1);
        }
    }

    [Fact]
    public void RampMatchesTheWindowsApiContract()
    {
        // SetDeviceGammaRamp always reads three contiguous 256-entry WORD
        // tables (768 values). A larger table is silently misread and the call
        // fails, which is what broke the live preview before.
        Assert.Equal(256, GammaRampBuilder.EntriesPerChannel);
        Assert.Equal(768, GammaRampBuilder.TotalEntries);
        Assert.Equal(768, GammaRampBuilder.Build(AdjustmentSettings.Neutral).Length);
        Assert.Equal(768, GammaRampBuilder.BuildIdentity().Length);
    }

    [Fact]
    public void IdentityRampIsMonotonicallyIncreasingAndSpansTheFullRange()
    {
        var identity = GammaRampBuilder.BuildIdentity();

        Assert.Equal(GammaRampBuilder.TotalEntries, identity.Length);

        // Each channel ramp is independent: check monotonicity within a channel.
        foreach (var channel in new[] { 0, 1, 2 })
        {
            var offset = channel * GammaRampBuilder.EntriesPerChannel;
            Assert.Equal(0, identity[offset]);
            Assert.Equal(65535, identity[offset + GammaRampBuilder.EntriesPerChannel - 1]);

            for (var i = 1; i < GammaRampBuilder.EntriesPerChannel; i++)
            {
                Assert.True(identity[offset + i] >= identity[offset + i - 1]);
            }
        }
    }

    [Fact]
    public void HigherGammaDarkensMidtones()
    {
        var neutral = GammaRampBuilder.Build(AdjustmentSettings.Neutral);
        var dark = GammaRampBuilder.Build(AdjustmentSettings.Neutral with { Gamma = 2.6 });

        var mid = GammaRampBuilder.EntriesPerChannel / 2;
        Assert.True(dark[mid] < neutral[mid]);
    }

    [Fact]
    public void BrightnessLiftsTheWholeRamp()
    {
        var neutral = GammaRampBuilder.Build(AdjustmentSettings.Neutral);
        var bright = GammaRampBuilder.Build(AdjustmentSettings.Neutral with { Brightness = 0.3 });

        for (var i = 0; i < bright.Length; i++)
        {
            Assert.True(bright[i] >= neutral[i]);
        }
    }

    [Fact]
    public void BlackLevelLiftsTheFloor()
    {
        var ramp = GammaRampBuilder.Build(AdjustmentSettings.Neutral with { BlackLevel = 0.1 });

        Assert.True(ramp[0] > 0);
    }

    [Fact]
    public void LowerGainDarkensOnlyItsChannel()
    {
        var neutral = GammaRampBuilder.Build(AdjustmentSettings.Neutral);
        var ramp = GammaRampBuilder.Build(AdjustmentSettings.Neutral with { GainR = 0.8 });

        var mid = GammaRampBuilder.EntriesPerChannel / 2;

        // Red channel darkened, green channel untouched.
        Assert.True(ramp[mid] < neutral[mid]);
        Assert.Equal(neutral[mid + GammaRampBuilder.EntriesPerChannel], ramp[mid + GammaRampBuilder.EntriesPerChannel]);
    }

    [Fact]
    public void SaturationDoesNotDistortPerChannelGammaRamps()
    {
        var neutral = GammaRampBuilder.Build(AdjustmentSettings.Neutral);
        var desaturated = GammaRampBuilder.Build(AdjustmentSettings.Neutral with { Saturation = 0.0 });

        Assert.Equal(neutral, desaturated);
    }

    [Fact]
    public void RampStaysMonotonicAtExtremeSettings()
    {
        // The UI now allows tone at -100 %..+100 % and gamma 1.0..3.5; every
        // channel ramp must remain non-decreasing at those extremes.
        var settings = new AdjustmentSettings
        {
            Brightness = 1.0,
            Contrast = 1.0,
            Shadows = 1.0,
            Highlights = 1.0,
            BlackLevel = 0.10,
            WhiteLevel = 0.90,
            Gamma = 3.5,
            GainR = 0.5,
            GainG = 0.5,
            GainB = 0.5,
            Saturation = 2.0,
        };

        AssertMonotonicRamp(GammaRampBuilder.Build(settings));

        settings = settings with
        {
            Brightness = -1.0,
            Contrast = -1.0,
            Shadows = -1.0,
            Highlights = -1.0,
            Gamma = 1.0,
            BlackLevel = 0.0,
            WhiteLevel = 1.0,
            GainR = 1.0,
            GainG = 1.0,
            GainB = 1.0,
            Saturation = 0.0,
        };

        AssertMonotonicRamp(GammaRampBuilder.Build(settings));
    }

    private static void AssertMonotonicRamp(ushort[] ramp)
    {
        Assert.Equal(GammaRampBuilder.TotalEntries, ramp.Length);

        foreach (var channel in new[] { 0, 1, 2 })
        {
            var offset = channel * GammaRampBuilder.EntriesPerChannel;
            for (var i = 1; i < GammaRampBuilder.EntriesPerChannel; i++)
            {
                Assert.True(
                    ramp[offset + i] >= ramp[offset + i - 1],
                    $"Ramp decreased in channel {channel} at index {i}.");
            }
        }
    }
}
