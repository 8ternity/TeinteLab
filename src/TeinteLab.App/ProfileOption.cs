using TeinteLab.Windows.Profiles;

namespace TeinteLab.App;

/// <summary>
/// Wraps a saved profile for the profile selector. The profile Windows
/// associates with the display is marked "(actif)" so the user can tell which
/// look applies right now without opening the line below.
/// </summary>
public sealed record ProfileOption(SavedProfile Profile, bool IsActive)
{
    // The suffix already carries its own parentheses ("(actif)"): wrapping
    // it in a second pair rendered "((actif))".
    public override string ToString() =>
        IsActive ? $"{Profile.Name}  {Loc.Get("ProfileActiveSuffix")}" : Profile.Name;
}
