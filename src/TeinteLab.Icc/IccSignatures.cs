namespace TeinteLab.Icc;

/// <summary>ICC tag and type signatures used by TeinteLab.</summary>
public static class IccSignatures
{
    public const uint ProfileDescription = 0x64657363; // 'desc'
    public const uint Copyright = 0x63707274;          // 'cprt'
    public const uint MediaWhitePoint = 0x77747074;    // 'wtpt'
    public const uint MediaBlackPoint = 0x626B7074;    // 'bkpt'
    public const uint ChromaticAdaptation = 0x63686164; // 'chad'
    public const uint RedColorant = 0x7258595A;        // 'rXYZ'
    public const uint GreenColorant = 0x6758595A;      // 'gXYZ'
    public const uint BlueColorant = 0x6258595A;       // 'bXYZ'
    public const uint RedTrc = 0x72545243;             // 'rTRC'
    public const uint GreenTrc = 0x67545243;           // 'gTRC'
    public const uint BlueTrc = 0x62545243;            // 'bTRC'
    public const uint Luminance = 0x6C756D69;          // 'lumi'
    public const uint Mhc2 = 0x4D484332;               // 'MHC2'

    public const uint XyzType = 0x58595A20;            // 'XYZ '
    public const uint CurveType = 0x63757276;          // 'curv'
    public const uint ParametricCurveType = 0x70617261; // 'para'
    public const uint S15Fixed16ArrayType = 0x73663332; // 'sf32'
    public const uint MultiLocalizedUnicodeType = 0x6D6C7563; // 'mluc'

    public const uint DisplayClass = 0x6D6E7472;       // 'mntr'
    public const uint RgbColorSpace = 0x52474220;      // 'RGB '
    public const uint XyzPcs = 0x58595A20;             // 'XYZ '
    public const uint AcspSignature = 0x61637370;      // 'acsp'
    public const uint WindowsPlatform = 0x4D534654;    // 'MSFT'
    public const uint TeinteLabCreator = 0x544C4142;   // 'TLAB'

    public const uint ProfileVersion430 = 0x04300000;

    public static string ToSignatureString(uint signature) =>
        new(
        [
            (char)((signature >> 24) & 0xFF),
            (char)((signature >> 16) & 0xFF),
            (char)((signature >> 8) & 0xFF),
            (char)(signature & 0xFF),
        ]);
}
