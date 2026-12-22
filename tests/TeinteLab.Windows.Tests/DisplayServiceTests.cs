using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;
using Xunit;

namespace TeinteLab.Windows.Tests;

[Trait("Category", "Integration")]
public sealed class DisplayServiceTests
{
    [Fact]
    public void EnumeratesAtLeastOneActiveDisplay()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var displays = new DisplayService().EnumerateDisplays();

        Assert.NotEmpty(displays);
        Assert.All(displays, display =>
        {
            Assert.False(string.IsNullOrWhiteSpace(display.GdiDeviceName));
            Assert.False(string.IsNullOrWhiteSpace(display.FriendlyName));
        });
    }

    [Fact]
    public void EveryDisplayCanBeQueriedThroughWcs()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var displays = new DisplayService().EnumerateDisplays();
        var profiles = new ColorProfileService();

        foreach (var display in displays)
        {
            var scope = profiles.GetUserScope(display.Id);
            _ = profiles.GetDefaultProfile(display.Id, scope, ProfileSubtype.StandardDisplayColorMode);
            _ = profiles.GetDefaultProfile(display.Id, scope, ProfileSubtype.ExtendedDisplayColorMode);
            _ = profiles.GetAssociatedProfiles(display.Id, scope);
            _ = profiles.GetMhc2Capability(display.Id, scope);
        }
    }

    [Fact]
    public void DisplayIdsAreUnique()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var displays = new DisplayService().EnumerateDisplays();
        var ids = displays.Select(display => display.Id).ToArray();

        Assert.Equal(ids.Length, ids.Distinct().Count());
    }
}
