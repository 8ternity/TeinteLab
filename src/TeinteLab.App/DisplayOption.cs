using TeinteLab.Windows.Displays;

namespace TeinteLab.App;

/// <summary>
/// Wraps a display for the selector combo so the user can tell which physical
/// screen is which: the combo shows "Écran N — model (\.\DISPLAYn)"
/// ("Display N — ..." in English).
/// </summary>
public sealed record DisplayOption(int Number, DisplayInfo Display)
{
    public override string ToString() =>
        $"{Loc.Get("DisplayNumber", Number)} — {Display.FriendlyName} ({Display.GdiDeviceName})";
}
