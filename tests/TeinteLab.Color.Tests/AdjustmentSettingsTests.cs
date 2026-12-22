using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class AdjustmentSettingsTests
{
    [Fact]
    public void DefaultSettingsAreFullyNeutral()
    {
        var settings = new AdjustmentSettings();

        Assert.True(settings.IsProfileNeutral);
        Assert.True(settings.IsFilterNeutral);
        Assert.True(settings.IsFullyNeutral);
    }

    [Fact]
    public void AnyProfileAdjustmentBreaksNeutrality()
    {
        var settings = AdjustmentSettings.Neutral with { Saturation = 1.1 };

        Assert.False(settings.IsProfileNeutral);
        Assert.True(settings.IsFilterNeutral);
    }

    [Fact]
    public void AnyFilterAdjustmentBreaksFilterNeutrality()
    {
        var settings = AdjustmentSettings.Neutral with { Sharpness = 10.0 };

        Assert.True(settings.IsProfileNeutral);
        Assert.False(settings.IsFilterNeutral);
    }

    [Fact]
    public void ClampingUsesPlanRanges()
    {
        var settings = new AdjustmentSettings
        {
            Brightness = 10.0,
            Contrast = -10.0,
            BlackLevel = -1.0,
            WhiteLevel = 2.0,
            Gamma = 9.0,
            TemperatureKelvin = 100.0,
            Tint = 500.0,
            GainR = 0.1,
            GainG = 2.0,
            Saturation = 5.0,
            HueRotationDegrees = 720.0,
            Vibrance = 500.0,
            Sharpness = 500.0,
        }.Clamped();

        Assert.Equal(1.0, settings.Brightness);
        Assert.Equal(-1.0, settings.Contrast);
        Assert.Equal(0.0, settings.BlackLevel);
        Assert.Equal(1.0, settings.WhiteLevel);
        Assert.Equal(3.5, settings.Gamma);
        Assert.Equal(4000.0, settings.TemperatureKelvin);
        Assert.Equal(100.0, settings.Tint);
        Assert.Equal(0.5, settings.GainR);
        Assert.Equal(1.0, settings.GainG);
        Assert.Equal(2.0, settings.Saturation);
        Assert.Equal(180.0, settings.HueRotationDegrees);
        Assert.Equal(100.0, settings.Vibrance);
        Assert.Equal(100.0, settings.Sharpness);
    }

    [Fact]
    public void ValuesEqualAcceptsIdenticalSettingsWithDistinctColorRangeLists()
    {
        var first = (AdjustmentSettings.Neutral with
        {
            Gamma = 2.4,
            ColorRanges = [new ColorRangeAdjustment(10.0, 5.0, -2.0)],
        }).Clamped();
        var second = (AdjustmentSettings.Neutral with
        {
            Gamma = 2.4,
            ColorRanges = [new ColorRangeAdjustment(10.0, 5.0, -2.0)],
        }).Clamped();

        Assert.True(AdjustmentSettings.ValuesEqual(first, second));
    }

    [Fact]
    public void ValuesEqualRejectsDifferentScalarOrColorRange()
    {
        var baseSettings = (AdjustmentSettings.Neutral with { Gamma = 2.4 }).Clamped();

        Assert.False(AdjustmentSettings.ValuesEqual(
            baseSettings,
            (AdjustmentSettings.Neutral with { Gamma = 2.5 }).Clamped()));

        var changedRange = baseSettings with
        {
            ColorRanges = baseSettings.ColorRanges
                .Select((range, index) => index == 0
                    ? new ColorRangeAdjustment(1.0, 0.0, 0.0)
                    : range)
                .ToArray(),
        };
        Assert.False(AdjustmentSettings.ValuesEqual(baseSettings, changedRange));
    }

    [Fact]
    public void ValuesEqualHandlesNulls()
    {
        Assert.True(AdjustmentSettings.ValuesEqual(null, null));
        Assert.False(AdjustmentSettings.ValuesEqual(AdjustmentSettings.Neutral, null));
        Assert.False(AdjustmentSettings.ValuesEqual(null, AdjustmentSettings.Neutral));
    }

    [Fact]
    public void ClampingFillsMissingColorRanges()
    {
        var settings = new AdjustmentSettings
        {
            ColorRanges = [new ColorRangeAdjustment(5.0, 10.0, 20.0)],
        }.Clamped();

        Assert.Equal(AdjustmentSettings.ColorRangeCount, settings.ColorRanges.Count);
        Assert.Equal(new ColorRangeAdjustment(5.0, 10.0, 20.0), settings.ColorRanges[0]);
        Assert.True(settings.ColorRanges[7].IsNeutral);
    }
}
