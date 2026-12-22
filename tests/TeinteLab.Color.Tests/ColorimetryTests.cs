using TeinteLab.Color;
using Xunit;

namespace TeinteLab.Color.Tests;

public sealed class ColorimetryTests
{
    [Fact]
    public void SrgbRoundTripIsIdentity()
    {
        var rgbToXyz = Colorimetry.RgbToXyz(RgbPrimaries.Srgb);
        var xyzToRgb = Colorimetry.XyzToRgb(RgbPrimaries.Srgb);
        var rgb = new Vec3(0.2, 0.6, 0.9);

        var roundTrip = xyzToRgb * (rgbToXyz * rgb);

        Assert.True(rgb.IsApproximatelyEqual(roundTrip, 1e-12));
    }

    [Fact]
    public void SrgbWhiteMapsToD65()
    {
        var xyz = Colorimetry.RgbToXyz(RgbPrimaries.Srgb) * Vec3.One;

        Assert.True(xyz.IsApproximatelyEqual(Colorimetry.D65, 1e-3));
    }

    [Fact]
    public void D50AdaptedSrgbColorantsMatchIccReference()
    {
        var pcs = Colorimetry.RgbToPcsD50(RgbPrimaries.Srgb);

        Assert.Equal(0.4361, pcs.M00, 2);
        Assert.Equal(0.2225, pcs.M10, 2);
        Assert.Equal(0.0139, pcs.M20, 2);

        Assert.Equal(0.3851, pcs.M01, 2);
        Assert.Equal(0.7169, pcs.M11, 2);
        Assert.Equal(0.0971, pcs.M21, 2);

        Assert.Equal(0.1431, pcs.M02, 2);
        Assert.Equal(0.0606, pcs.M12, 2);
        Assert.Equal(0.7142, pcs.M22, 2);
    }

    [Fact]
    public void BradfordD65ToD50MatchesReference()
    {
        var adaptation = Colorimetry.Bradford(Colorimetry.D65, Colorimetry.D50);

        Assert.Equal(1.0478, adaptation.M00, 2);
        Assert.Equal(0.0229, adaptation.M01, 2);
        Assert.Equal(-0.0501, adaptation.M02, 2);

        Assert.Equal(0.0295, adaptation.M10, 2);
        Assert.Equal(0.9905, adaptation.M11, 2);
        Assert.Equal(-0.0170, adaptation.M12, 2);

        Assert.Equal(-0.0092, adaptation.M20, 2);
        Assert.Equal(0.0150, adaptation.M21, 2);
        Assert.Equal(0.7521, adaptation.M22, 2);
    }

    [Fact]
    public void BradfordWithSameWhiteIsIdentity()
    {
        var adaptation = Colorimetry.Bradford(Colorimetry.D65, Colorimetry.D65);

        Assert.True(adaptation.IsApproximatelyEqual(Mat3.Identity, 1e-12));
    }

    [Fact]
    public void BradfordMapsSourceWhiteToTargetWhite()
    {
        var adaptation = Colorimetry.Bradford(Colorimetry.D65, Colorimetry.D50);
        var mapped = adaptation * Colorimetry.D65;

        Assert.True(mapped.IsApproximatelyEqual(Colorimetry.D50, 1e-10));
    }
}
