using System.Globalization;
using System.IO;
using System.Text.Json;
using TeinteLab.Color;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;
using Xunit;

namespace TeinteLab.Windows.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private static readonly JsonSerializerOptions LegacyJsonOptions = new() { WriteIndented = true };

    private readonly string _directory;

    public ProfileStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "teintelab-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Test cleanup is best effort.
        }
    }

    [Fact]
    public void FirstReadSeedsTheDefaultProfileFromTheMonitorKeyedFile()
    {
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x10F83, 0);
        var legacy = AdjustmentSettings.Neutral with { Gamma = 2.6, Brightness = 0.25 };
        WriteLegacySettings(DisplayProfileKey.ForDisplay(display) + ".json", legacy);

        var store = new ProfileStore(_directory);
        var profiles = store.List(display, "TeinteLab_0000000000010F83_0.icc");

        var profile = Assert.Single(profiles);
        Assert.Equal("default", profile.Key);
        Assert.Equal("TeinteLab_0000000000010F83_0.icc", profile.IccFileName);
        Assert.Equal(2.6, profile.Settings.Gamma, 3);
        Assert.Equal(0.25, profile.Settings.Brightness, 3);
        Assert.False(string.IsNullOrWhiteSpace(profile.Name));

        // The new layout exists on disk, so the next launch does not re-seed.
        Assert.True(File.Exists(Path.Combine(
            _directory,
            DisplayProfileKey.ForDisplay(display),
            "default.json")));
    }

    [Fact]
    public void FirstReadMigratesTheLuidKeyedFileAfterAReLuid()
    {
        // The adapter LUID changes at every boot: the file still carries the old
        // one, the display reports the new one.
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);
        var legacy = AdjustmentSettings.Neutral with { Gamma = 2.6 };
        WriteLegacySettings("0000000000010F83_0.json", legacy);

        var profiles = new ProfileStore(_directory).List(display, null);

        Assert.Equal(2.6, Assert.Single(profiles).Settings.Gamma, 3);
    }

    [Fact]
    public void ListWithoutActiveProfileUsesTheTeinteLabNamingConvention()
    {
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);

        var profile = Assert.Single(new ProfileStore(_directory).List(display, "sRGB Color Space Profile.icm"));

        Assert.Equal($"TeinteLab_{DisplayProfileKey.ForDisplay(display)}.icc", profile.IccFileName);
        Assert.True(profile.Settings.IsFullyNeutral);
    }

    [Fact]
    public void FirstReadAdoptsTheLegacyIccWhenWindowsUsesAForeignProfile()
    {
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4354", 0x11ABD, 1);
        File.WriteAllBytes(Path.Combine(_directory, "TeinteLab_0000000000010F83_1.icc"), new byte[132]);
        File.WriteAllBytes(Path.Combine(_directory, "TeinteLab_0000000000010F83_0.icc"), new byte[132]);
        File.WriteAllBytes(Path.Combine(_directory, "TeinteLab_0000000000010F83_1_Soir.icc"), new byte[132]);

        var profile = Assert.Single(
            new ProfileStore(_directory).List(display, "CalibratedDisplayProfile-5.icc"));

        // The source id picks the display's file; another source id and a
        // custom-named profile are not adopted.
        Assert.Equal("TeinteLab_0000000000010F83_1.icc", profile.IccFileName);
    }

    [Fact]
    public void SavingSeveralProfilesKeepsThemApart()
    {
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);
        var store = new ProfileStore(_directory);
        _ = store.List(display, "TeinteLab_monitor_x.icc");

        var work = store.Save(display, new SavedProfile
        {
            Key = string.Empty,
            Name = "Bureau",
            IccFileName = "TeinteLab_monitor_x_Bureau.icc",
            Settings = AdjustmentSettings.Neutral with { Gamma = 2.2 },
        });

        var cinema = store.Save(display, new SavedProfile
        {
            Key = string.Empty,
            Name = "Cinéma",
            IccFileName = "TeinteLab_monitor_x_Cinema.icc",
            Settings = AdjustmentSettings.Neutral with { Gamma = 2.4, Saturation = 1.1 },
        });

        Assert.NotEqual(work.Key, cinema.Key);

        var profiles = store.List(display, cinema.IccFileName);
        Assert.Equal(3, profiles.Count);
        Assert.Equal("default", profiles[0].Key);
        Assert.Contains(profiles, profile => profile.Key == cinema.Key);

        var reloaded = store.Load(display, cinema.Key);
        Assert.NotNull(reloaded);
        Assert.Equal("Cinéma", reloaded!.Name);
        Assert.Equal("TeinteLab_monitor_x_Cinema.icc", reloaded.IccFileName);
        Assert.Equal(2.4, reloaded.Settings.Gamma, 3);
    }

    [Fact]
    public void NewProfilesWithTheSameNameGetDistinctKeys()
    {
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);
        var store = new ProfileStore(_directory);

        var first = store.Save(display, Simple("Jeu", "a.icc"));
        var second = store.Save(display, Simple("Jeu", "b.icc"));

        Assert.Equal("Jeu", first.Key);
        Assert.Equal("Jeu (2)", second.Key);
        Assert.Equal(2, store.List(display).Count);
    }

    [Fact]
    public void TheDefaultProfileCannotBeOverwrittenByName()
    {
        var display = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);
        var store = new ProfileStore(_directory);
        var seeded = Assert.Single(store.List(display, null));

        var saved = store.Save(display, Simple("default", "c.icc"));

        Assert.NotEqual("default", saved.Key);

        var profiles = store.List(display);
        Assert.Equal(2, profiles.Count);
        Assert.Equal("default", profiles[0].Key);
        Assert.Equal(seeded.IccFileName, profiles[0].IccFileName);
        Assert.Contains(profiles, profile => profile.IccFileName == "c.icc");
    }

    [Theory]
    [InlineData("Cinéma", "Cinéma")]
    [InlineData("  Soir  ", "Soir")]
    [InlineData("a/b:c", "a_b_c")]
    [InlineData("...", "profil")]
    [InlineData("", "profil")]
    public void ProfileNamesBecomeSafeKeys(string name, string expected)
    {
        Assert.Equal(expected, ProfileStore.ToKey(name));
    }

    [Fact]
    public void ListAllSpansDisplaysWithoutSeeding()
    {
        var first = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);
        var second = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4354", 0x11ABD, 1);
        var store = new ProfileStore(_directory);

        _ = store.Save(first, Simple("Bureau", "TeinteLab_first_Bureau.icc"));
        _ = store.Save(second, Simple("Cinéma", "TeinteLab_second_Cinema.icc"));

        var all = store.ListAll();

        Assert.Equal(2, all.Count);
        Assert.Contains(all, entry => entry.Profile.Name == "Bureau"
            && entry.FolderKey == DisplayProfileKey.ForDisplay(first));
        Assert.Contains(all, entry => entry.Profile.Name == "Cinéma"
            && entry.FolderKey == DisplayProfileKey.ForDisplay(second));
    }

    [Fact]
    public void DeleteByFolderKeyRemovesOnlyThatProfile()
    {
        var first = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4353", 0x11ABD, 0);
        var second = CreateDisplay("\\\\?\\DISPLAY#GSM5B7B#5&2b1&0&UID4354", 0x11ABD, 1);
        var store = new ProfileStore(_directory);

        var savedFirst = store.Save(first, Simple("Bureau", "TeinteLab_first_Bureau.icc"));
        _ = store.Save(second, Simple("Cinéma", "TeinteLab_second_Cinema.icc"));

        store.Delete(DisplayProfileKey.ForDisplay(first), savedFirst.Key);

        var remaining = Assert.Single(store.ListAll());
        Assert.Equal("Cinéma", remaining.Profile.Name);
        Assert.Null(store.Load(first, savedFirst.Key));
    }

    private static SavedProfile Simple(string name, string icc) =>
        new()
        {
            Key = string.Empty,
            Name = name,
            IccFileName = icc,
            Settings = AdjustmentSettings.Neutral,
        };

    private void WriteLegacySettings(string fileName, AdjustmentSettings settings)
    {
        File.WriteAllText(
            Path.Combine(_directory, fileName),
            JsonSerializer.Serialize(settings, LegacyJsonOptions));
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
