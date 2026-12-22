namespace TeinteLab.Windows.Profiles;

/// <summary>Scope in which a display/profile association is stored.</summary>
public enum ProfileScope
{
    SystemWide = 0,
    CurrentUser = 1,
}

/// <summary>Sub-type of an ICC display profile association.</summary>
public enum ProfileSubtype
{
    Perceptual = 0,
    RelativeColorimetric = 1,
    Saturation = 2,
    AbsoluteColorimetric = 3,
    StandardDisplayColorMode = 7,
    ExtendedDisplayColorMode = 8,
}

/// <summary>Hardware colour correction capabilities of a display path.</summary>
public readonly record struct Mhc2Capability(
    bool IsSupported,
    uint MaxRegammaLutEntryCount,
    uint CscXyzMatrixRows,
    uint CscXyzMatrixColumns)
{
    public static Mhc2Capability Unknown => new(false, 0, 0, 0);
}
