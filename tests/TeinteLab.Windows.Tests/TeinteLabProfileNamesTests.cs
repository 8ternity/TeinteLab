using TeinteLab.Windows.Profiles;
using Xunit;

namespace TeinteLab.Windows.Tests;

public sealed class TeinteLabProfileNamesTests
{
    [Theory]
    [InlineData("TeinteLab_monitor_BD1C963C5359AF9F33B5CA98_Bureau.icc", true)]
    [InlineData("TeinteLab_0000000000010F83_1.icc", true)]
    [InlineData("TeinteLab-5500K.icc", true)]
    [InlineData("teintelab_monitor_ABC_Bureau.ICC", true)]
    [InlineData("sRGB Color Space Profile.icm", false)]
    [InlineData("CalibratedDisplayProfile-5.icc", false)]
    [InlineData("TeinteLab_monitor_ABC_Bureau.icm", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsTeinteLabProfile_ClassifiesNames(string? fileName, bool expected) =>
        Assert.Equal(expected, TeinteLabProfileNames.IsTeinteLabProfile(fileName));

    [Fact]
    public void GetStaleAssociations_RemovesOtherTeinteLabProfiles_Only()
    {
        var associated = new[]
        {
            "sRGB Color Space Profile.icm",
            "TeinteLab_0000000000010F83_1.icc",
            "TeinteLab_monitor_BD1C963C5359AF9F33B5CA98_Bureau.icc",
            "TeinteLab_monitor_BD1C963C5359AF9F33B5CA98_Cinema.icc",
            "CalibratedDisplayProfile-5.icc",
        };

        var stale = TeinteLabProfileNames.GetStaleAssociations(
            associated,
            "TeinteLab_monitor_BD1C963C5359AF9F33B5CA98_Cinema.icc");

        var expected = new[]
        {
            "TeinteLab_0000000000010F83_1.icc",
            "TeinteLab_monitor_BD1C963C5359AF9F33B5CA98_Bureau.icc",
        };
        Assert.Equal(expected, stale);
    }

    [Fact]
    public void GetStaleAssociations_KeepsTargetCaseInsensitively_AndDeDuplicates()
    {
        var associated = new[]
        {
            "TEINTELAB_monitor_ABC_Cinema.icc",
            "TeinteLab_monitor_ABC_Bureau.icc",
            "TeinteLab_monitor_ABC_Bureau.icc",
        };

        var stale = TeinteLabProfileNames.GetStaleAssociations(
            associated,
            "TeinteLab_monitor_ABC_Cinema.icc");

        var expected = new[] { "TeinteLab_monitor_ABC_Bureau.icc" };
        Assert.Equal(expected, stale);
    }

    [Fact]
    public void GetStaleAssociations_EmptyWhenOnlyTargetIsAssociated()
    {
        var associated = new[] { "TeinteLab_monitor_ABC_Cinema.icc" };
        Assert.Empty(TeinteLabProfileNames.GetStaleAssociations(
            associated,
            "TeinteLab_monitor_ABC_Cinema.icc"));
    }

    [Fact]
    public void SpoolPathFor_PointsIntoTheSystemColourDirectory()
    {
        var path = ColorProfileService.SpoolPathFor("TeinteLab_monitor_ABC_Cinema.icc");

        Assert.Equal(
            Path.Combine(
                Environment.SystemDirectory,
                "spool",
                "drivers",
                "color",
                "TeinteLab_monitor_ABC_Cinema.icc"),
            path);
    }
}
