using TeinteLab.Windows.Profiles;

namespace TeinteLab.App;

/// <summary>
/// Wraps a profile found across every display for the deletion dropdown in
/// the Options pane. The folder key identifies the display folder without
/// needing a <see cref="TeinteLab.Windows.Displays.DisplayInfo"/>.
/// </summary>
public sealed record DeleteProfileOption(StoredProfile Entry)
{
    public override string ToString() =>
        $"{Entry.Profile.Name} ({Entry.Profile.IccFileName})";
}
