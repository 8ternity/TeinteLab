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

    public static TheoryData<AdjustmentSettings> Looks => new()
    {
        new AdjustmentSettings { TemperatureKelvin = 5000.0 },
        new AdjustmentSettings { TemperatureKelvin = 9300.0, Tint = 40.0 },
        new AdjustmentSettings { GainR = 0.5 },
        new AdjustmentSettings { TemperatureKelvin = 4000.0, Saturation = 0.5, HueRotationDegrees = 20.0 },
        new AdjustmentSettings { Brightness = 0.4, Contrast = -0.3, Gamma = 2.6, BlackLevel = 0.05, WhiteLevel = 0.95 },
    };

    [Theory]
    [MemberData(nameof(Looks))]
    public void GreysMatchTheIccPath(AdjustmentSettings settings)
    {
        var ramp = GammaRampBuilder.Build(settings);

        for (var i = 0; i < GammaRampBuilder.EntriesPerChannel; i++)
        {
            var expected = IccGrey(settings, i / 255.0);
            for (var channel = 0; channel < 3; channel++)
            {
                AssertLevel(expected[channel], ramp[(channel * GammaRampBuilder.EntriesPerChannel) + i]);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Looks))]
    public void RelativeRampIsIdentityWhenNothingChanged(AdjustmentSettings settings) =>
        Assert.Equal(GammaRampBuilder.BuildIdentity(), GammaRampBuilder.BuildRelative(settings, settings));

    [Theory]
    [MemberData(nameof(Looks))]
    public void RelativeRampOverNeutralMatchesTheAbsoluteRamp(AdjustmentSettings settings)
    {
        var absolute = GammaRampBuilder.Build(settings);
        var relative = GammaRampBuilder.BuildRelative(settings, AdjustmentSettings.Neutral);

        for (var i = 0; i < absolute.Length; i++)
        {
            Assert.InRange(relative[i], absolute[i] - 20, absolute[i] + 20);
        }
    }

    [Theory]
    [MemberData(nameof(Looks))]
    public void RelativeRampOnTopOfTheAppliedProfileGivesTheNewLook(AdjustmentSettings applied)
    {
        var edited = applied with { Brightness = applied.Brightness + 0.1, GainB = 0.9 };
        var ramp = GammaRampBuilder.BuildRelative(edited, applied);

        AssertMonotonicRamp(ramp);
        for (var i = 0; i <= 255; i++)
        {
            // What the profile outputs is what the gamma ramp receives.
            var profile = IccGrey(applied, i / 255.0);
            var expected = IccGrey(edited, i / 255.0);
            for (var channel = 0; channel < 3; channel++)
            {
                AssertLevel(expected[channel], ReadRamp(ramp, channel, profile[channel]));
            }
        }
    }

    [Fact]
    public void RelativeRampStaysMonotonicBetweenExtremes()
    {
        var bright = new AdjustmentSettings { Brightness = 1.0, Shadows = 1.0, Highlights = 1.0, Gamma = 1.0, BlackLevel = 0.1 };
        var dark = new AdjustmentSettings { Brightness = -1.0, Contrast = 1.0, Gamma = 3.5, GainR = 0.5, WhiteLevel = 0.9 };

        AssertMonotonicRamp(GammaRampBuilder.BuildRelative(bright, dark));
        AssertMonotonicRamp(GammaRampBuilder.BuildRelative(dark, bright));
    }

    /// <summary>Documented MHC2 order: matrix in linear light, sRGB encoding, tone curve.</summary>
    private static double[] IccGrey(AdjustmentSettings settings, double encoded)
    {
        var linear = MatrixBuilder.BuildRgbMatrix(settings) * (Vec3.One * TransferFunctions.SrgbToLinear(encoded));
        return new[] { linear.X, linear.Y, linear.Z }
            .Select(value => CurveBuilder.Evaluate(TransferFunctions.LinearToSrgb(value), settings))
            .ToArray();
    }

    private static double ReadRamp(ushort[] ramp, int channel, double level)
    {
        var position = level * 255.0;
        var index = Math.Min((int)position, 254);
        var offset = (channel * GammaRampBuilder.EntriesPerChannel) + index;
        return ramp[offset] + ((position - index) * (ramp[offset + 1] - ramp[offset]));
    }

    /// <summary>Within half of an 8-bit step.</summary>
    private static void AssertLevel(double expected, double rampValue) =>
        Assert.InRange(rampValue / 65535.0, expected - (0.5 / 255.0), expected + (0.5 / 255.0));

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
