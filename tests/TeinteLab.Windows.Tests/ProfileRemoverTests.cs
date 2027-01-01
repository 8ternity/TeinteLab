using TeinteLab.Windows.Profiles;
using TeinteLab.Windows.Safety;
using Xunit;

namespace TeinteLab.Windows.Tests;

public class ProfileRemoverTests
{
    [Theory]
    [InlineData("")]
    [InlineData("sRGB Color Space Profile.icm")]
    [InlineData("VendorCalibration.icc")]
    [InlineData("TeinteLab.txt")]
    [InlineData(@"TeinteLab\..\VendorCalibration.icc")]
    [InlineData("TeinteLab/../VendorCalibration.icc")]
    public void RefusesFilesTeinteLabDidNotWrite(string iccFileName)
    {
        Assert.Throws<ArgumentException>(() => Create().TryRemove([], iccFileName, elevated: false));
    }

    [Fact]
    public void ProfileUnknownToWindowsIsAlreadyRemoved()
    {
        var name = $"TeinteLab_test_{Guid.NewGuid():N}.icc";

        Assert.True(Create().TryRemove([], name, elevated: false));
    }

    private static ProfileRemover Create()
    {
        var profiles = new ColorProfileService();
        return new ProfileRemover(profiles, new SafetyService(new SafetyJournal(), profiles));
    }
}
