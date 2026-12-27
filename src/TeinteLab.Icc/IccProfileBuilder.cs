using System.Buffers.Binary;
using System.Text;
using TeinteLab.Color;

namespace TeinteLab.Icc;

/// <summary>
/// Builds ICC v4 display profiles containing an MHC2 tag.
/// The profile describes an sRGB display after the MHC2 transform has been applied.
/// </summary>
public static class IccProfileBuilder
{
    private const int HeaderSize = 128;

    public static byte[] Build(DisplayProfileSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (string.IsNullOrWhiteSpace(spec.Description))
        {
            throw new ArgumentException("A profile description is required.", nameof(spec));
        }

        if (spec.MaxLuminanceNits <= 0 || spec.MinLuminanceNits < 0 || spec.MinLuminanceNits >= spec.MaxLuminanceNits)
        {
            throw new ArgumentException("Luminance values must satisfy 0 <= min < max.", nameof(spec));
        }

        if (spec.ToneCurveEntryCount < 2 || spec.ToneCurveEntryCount > 4096)
        {
            throw new ArgumentException("Tone curve entry count must be between 2 and 4096.", nameof(spec));
        }

        var mhc2 = spec.Mhc2 ?? Mhc2Tag.CreateNeutral(spec.MaxLuminanceNits, spec.MinLuminanceNits);
        var tags = new List<(uint Signature, byte[] Data)>
        {
            (IccSignatures.ProfileDescription, BuildMluc(spec.Description)),
            (IccSignatures.Copyright, BuildMluc(spec.Copyright)),
            (IccSignatures.MediaWhitePoint, BuildXyz(Colorimetry.D50)),
            (IccSignatures.ChromaticAdaptation, BuildSf32(
                Colorimetry.Bradford(spec.Primaries.White.ToXyz(), Colorimetry.D50))),
        };

        var pcsColorants = Colorimetry.RgbToPcsD50(spec.Primaries);
        tags.Add((IccSignatures.RedColorant, BuildXyz(pcsColorants.Column(0))));
        tags.Add((IccSignatures.GreenColorant, BuildXyz(pcsColorants.Column(1))));
        tags.Add((IccSignatures.BlueColorant, BuildXyz(pcsColorants.Column(2))));

        var toneCurve = BuildCurve(TransferFunctions.SampleSrgbEotf(spec.ToneCurveEntryCount));
        tags.Add((IccSignatures.RedTrc, toneCurve));
        tags.Add((IccSignatures.GreenTrc, toneCurve));
        tags.Add((IccSignatures.BlueTrc, toneCurve));

        // ST.2086 max full-frame luminance. Windows reads Y as nits.
        tags.Add((IccSignatures.Luminance, BuildXyz(new Vec3(0.0, spec.MaxLuminanceNits, 0.0))));
        tags.Add((IccSignatures.Mhc2, mhc2.ToByteArray()));

        return Assemble(tags, spec.CreationTime ?? DateTimeOffset.UtcNow);
    }

    public static byte[] BuildNeutral(
        string description,
        double maxLuminanceNits = 200.0,
        double minLuminanceNits = 0.1) =>
        Build(new DisplayProfileSpec
        {
            Description = description,
            MaxLuminanceNits = maxLuminanceNits,
            MinLuminanceNits = minLuminanceNits,
        });

    private static byte[] Assemble(
        List<(uint Signature, byte[] Data)> tags,
        DateTimeOffset creationTime)
    {
        var tagTableSize = 4 + (tags.Count * 12);
        var offsets = new int[tags.Count];
        var cursor = Align4(HeaderSize + tagTableSize);

        for (var i = 0; i < tags.Count; i++)
        {
            offsets[i] = cursor;
            cursor += tags[i].Data.Length;
            cursor = Align4(cursor);
        }

        var totalSize = cursor;
        var profile = new byte[totalSize];
        var span = profile.AsSpan();

        WriteUInt32(span, 0, (uint)totalSize);
        WriteUInt32(span, 4, IccSignatures.TeinteLabCreator);
        WriteUInt32(span, 8, IccSignatures.ProfileVersion430);
        WriteUInt32(span, 12, IccSignatures.DisplayClass);
        WriteUInt32(span, 16, IccSignatures.RgbColorSpace);
        WriteUInt32(span, 20, IccSignatures.XyzPcs);

        var utc = creationTime.UtcDateTime;
        WriteUInt16(span, 24, (ushort)utc.Year);
        WriteUInt16(span, 26, (ushort)utc.Month);
        WriteUInt16(span, 28, (ushort)utc.Day);
        WriteUInt16(span, 30, (ushort)utc.Hour);
        WriteUInt16(span, 32, (ushort)utc.Minute);
        WriteUInt16(span, 34, (ushort)utc.Second);

        WriteUInt32(span, 36, IccSignatures.AcspSignature);
        WriteUInt32(span, 40, IccSignatures.WindowsPlatform);

        // Profile flags, device manufacturer/model, attributes, rendering intent.
        WriteUInt32(span, 44, 0);
        WriteUInt32(span, 48, 0);
        WriteUInt32(span, 52, 0);
        WriteUInt64(span, 56, 0);
        WriteUInt32(span, 64, 0);

        // ICC PCS illuminant: D50 in s15Fixed16.
        WriteInt32(span, 68, 0x0000F6D6);
        WriteInt32(span, 72, 0x00010000);
        WriteInt32(span, 76, 0x0000D32D);

        WriteUInt32(span, 80, IccSignatures.TeinteLabCreator);
        // Bytes 84..99 are the profile ID; computed below.

        WriteUInt32(span, 128, (uint)tags.Count);
        for (var i = 0; i < tags.Count; i++)
        {
            var entryOffset = 132 + (i * 12);
            WriteUInt32(span, entryOffset, tags[i].Signature);
            WriteUInt32(span, entryOffset + 4, (uint)offsets[i]);
            WriteUInt32(span, entryOffset + 8, (uint)tags[i].Data.Length);
            tags[i].Data.CopyTo(span[offsets[i]..]);
        }

        var profileId = IccProfileId.Compute(profile);
        profileId.CopyTo(span[84..]);
        return profile;
    }

    private static byte[] BuildMluc(string text)
    {
        var utf16 = Encoding.BigEndianUnicode.GetBytes(text);
        using var writer = new BigEndianWriter();
        writer.WriteSignature(IccSignatures.MultiLocalizedUnicodeType);
        writer.WriteUInt32(0);
        writer.WriteUInt32(1);   // one record
        writer.WriteUInt32(12);  // record size
        writer.WriteUInt16(0x656E); // 'en'
        writer.WriteUInt16(0x5553); // 'US'
        writer.WriteUInt32((uint)utf16.Length);
        writer.WriteUInt32(28);  // string offset from tag start
        writer.WriteBytes(utf16);
        return writer.ToArray();
    }

    private static byte[] BuildXyz(Vec3 value)
    {
        using var writer = new BigEndianWriter();
        writer.WriteSignature(IccSignatures.XyzType);
        writer.WriteUInt32(0);
        writer.WriteS15Fixed16(value.X);
        writer.WriteS15Fixed16(value.Y);
        writer.WriteS15Fixed16(value.Z);
        return writer.ToArray();
    }

    private static byte[] BuildSf32(Mat3 matrix)
    {
        using var writer = new BigEndianWriter();
        writer.WriteSignature(IccSignatures.S15Fixed16ArrayType);
        writer.WriteUInt32(0);
        for (var row = 0; row < 3; row++)
        {
            var values = matrix.Row(row);
            writer.WriteS15Fixed16(values.X);
            writer.WriteS15Fixed16(values.Y);
            writer.WriteS15Fixed16(values.Z);
        }

        return writer.ToArray();
    }

    private static byte[] BuildCurve(ushort[] samples)
    {
        using var writer = new BigEndianWriter();
        writer.WriteSignature(IccSignatures.CurveType);
        writer.WriteUInt32(0);
        writer.WriteUInt32((uint)samples.Length);
        foreach (var sample in samples)
        {
            writer.WriteUInt16(sample);
        }

        return writer.ToArray();
    }

    private static int Align4(int value) => (value + 3) & ~3;

    private static void WriteUInt16(Span<byte> buffer, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16BigEndian(buffer[offset..], value);

    private static void WriteUInt32(Span<byte> buffer, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32BigEndian(buffer[offset..], value);

    private static void WriteInt32(Span<byte> buffer, int offset, int value) =>
        BinaryPrimitives.WriteInt32BigEndian(buffer[offset..], value);

    private static void WriteUInt64(Span<byte> buffer, int offset, ulong value) =>
        BinaryPrimitives.WriteUInt64BigEndian(buffer[offset..], value);
}
