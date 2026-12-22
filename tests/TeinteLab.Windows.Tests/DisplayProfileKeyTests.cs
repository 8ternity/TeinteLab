using TeinteLab.Windows.Displays;
using Xunit;

namespace TeinteLab.Windows.Tests;

public sealed class DisplayProfileKeyTests
{
    [Fact]
    public void StableKeyDependsOnTheDevicePathOnly()
    {
        var first = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0, 1);
        var second = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0, 2);

        // Same monitor, different LUID/source: the same settings file is used.
        Assert.Equal(DisplayProfileKey.ForDisplay(first), DisplayProfileKey.ForDisplay(second));
        Assert.StartsWith("monitor_", DisplayProfileKey.ForDisplay(first));
    }

    [Fact]
    public void DifferentMonitorsGetDifferentKeys()
    {
        var left = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0, 1);
        var right = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4354", 0, 2);

        Assert.NotEqual(DisplayProfileKey.ForDisplay(left), DisplayProfileKey.ForDisplay(right));
    }

    [Fact]
    public void MissingDevicePathFallsBackToTheLuidKey()
    {
        var display = CreateDisplay(string.Empty, 0x10F83, 0);

        Assert.Equal("0000000000010F83_0", DisplayProfileKey.ForDisplay(display));
    }

    [Theory]
    [InlineData("0000000000010F83_0", true)]
    [InlineData("0000000000011ABD_2", true)]
    [InlineData("monitor_32E5CB23B803349598B29F42", false)]
    [InlineData("0000000000010F83", false)]
    [InlineData("0000000000010F83_0000000000", false)]
    [InlineData("0000000000010F8G_0", false)]
    [InlineData("", false)]
    public void LegacyKeysAreRecognised(string key, bool expected)
    {
        Assert.Equal(expected, DisplayProfileKey.IsLegacyLuidKey(key));
    }

    private static DisplayInfo CreateDisplay(string devicePath, long luid, uint sourceId) =>
        new()
        {
            GdiDeviceName = "\\\\.\\DISPLAY1",
            FriendlyName = "Test",
            MonitorDevicePath = devicePath,
            Id = new DisplayId(luid, sourceId),
        };
}
