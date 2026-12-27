using System.Buffers.Binary;
using System.Text;
using TeinteLab.Color;

namespace TeinteLab.Icc;

/// <summary>
/// Minimal ICC reader used for validation and round-trip tests.
/// It intentionally understands only the tags TeinteLab writes.
/// </summary>
public sealed class IccProfileReader
{
    private static readonly uint[] RequiredTags =
    [
        IccSignatures.ProfileDescription,
        IccSignatures.Copyright,
        IccSignatures.MediaWhitePoint,
        IccSignatures.ChromaticAdaptation,
        IccSignatures.RedColorant,
        IccSignatures.GreenColorant,
        IccSignatures.BlueColorant,
        IccSignatures.RedTrc,
        IccSignatures.GreenTrc,
        IccSignatures.BlueTrc,
        IccSignatures.Luminance,
        IccSignatures.Mhc2,
    ];

    private readonly byte[] data;
    private readonly Dictionary<uint, (int Offset, int Size)> tags = [];

    public IccProfileReader(byte[] profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Length < 132)
        {
            throw new InvalidDataException("Profile is too short.");
        }

        data = profile;

        var declaredSize = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (declaredSize != profile.Length)
        {
            throw new InvalidDataException($"Header size {declaredSize} does not match file size {profile.Length}.");
        }

        var tagCount = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(128));
        if (tagCount < 0 || 132 + (tagCount * 12) > data.Length)
        {
            throw new InvalidDataException("Invalid tag table.");
        }

        for (var i = 0; i < tagCount; i++)
        {
            var entry = 132 + (i * 12);
            var signature = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(entry));
            var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(entry + 4));
            var size = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(entry + 8));

            if (offset < 0 || size < 0 || offset + size > data.Length)
            {
                throw new InvalidDataException($"Tag {IccSignatures.ToSignatureString(signature)} is outside the profile.");
            }

            tags[signature] = (offset, size);
        }
    }

    public int Size => data.Length;

    public uint Version => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(8));

    public uint DeviceClass => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(12));

    public uint ColorSpace => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16));

    public uint Pcs => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20));

    public IReadOnlyCollection<uint> TagSignatures => tags.Keys;

    public bool HasTag(uint signature) => tags.ContainsKey(signature);

    public byte[] GetTag(uint signature)
    {
        if (!tags.TryGetValue(signature, out var location))
        {
            throw new KeyNotFoundException($"Tag {IccSignatures.ToSignatureString(signature)} is missing.");
        }

        return data.AsSpan(location.Offset, location.Size).ToArray();
    }

    public string ReadDescription()
    {
        var tag = GetTag(IccSignatures.ProfileDescription);
        return ReadMluc(tag);
    }

    public Vec3 ReadXyz(uint signature)
    {
        var tag = GetTag(signature);
        if (tag.Length < 20)
        {
            throw new InvalidDataException("XYZ tag is too short.");
        }

        var type = BinaryPrimitives.ReadUInt32BigEndian(tag);
        if (type != IccSignatures.XyzType)
        {
            throw new InvalidDataException($"Tag {IccSignatures.ToSignatureString(signature)} is not an XYZ tag.");
        }

        return new Vec3(
            ReadS15Fixed16(tag, 8),
            ReadS15Fixed16(tag, 12),
            ReadS15Fixed16(tag, 16));
    }

    public Mat3 ReadSf32(uint signature)
    {
        var tag = GetTag(signature);
        if (tag.Length < 44)
        {
            throw new InvalidDataException("sf32 tag is too short.");
        }

        var type = BinaryPrimitives.ReadUInt32BigEndian(tag);
        if (type != IccSignatures.S15Fixed16ArrayType)
        {
            throw new InvalidDataException($"Tag {IccSignatures.ToSignatureString(signature)} is not an sf32 tag.");
        }

        return new Mat3(
            ReadS15Fixed16(tag, 8),
            ReadS15Fixed16(tag, 12),
            ReadS15Fixed16(tag, 16),
            ReadS15Fixed16(tag, 20),
            ReadS15Fixed16(tag, 24),
            ReadS15Fixed16(tag, 28),
            ReadS15Fixed16(tag, 32),
            ReadS15Fixed16(tag, 36),
            ReadS15Fixed16(tag, 40));
    }

    public ushort[] ReadCurve(uint signature)
    {
        var tag = GetTag(signature);
        if (tag.Length < 12)
        {
            throw new InvalidDataException("Curve tag is too short.");
        }

        var type = BinaryPrimitives.ReadUInt32BigEndian(tag);
        if (type != IccSignatures.CurveType)
        {
            throw new InvalidDataException($"Tag {IccSignatures.ToSignatureString(signature)} is not a curve tag.");
        }

        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(tag.AsSpan(8));
        if (count == 0)
        {
            return [];
        }

        if (count == 1)
        {
            var gamma = BinaryPrimitives.ReadUInt16BigEndian(tag.AsSpan(12)) / 256.0;
            return [(ushort)Math.Round(Math.Pow(0.5, gamma) * 65535.0)];
        }

        if (12 + (count * 2) > tag.Length)
        {
            throw new InvalidDataException("Curve data is truncated.");
        }

        var values = new ushort[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = BinaryPrimitives.ReadUInt16BigEndian(tag.AsSpan(12 + (i * 2)));
        }

        return values;
    }

    public Mhc2Tag ReadMhc2() => Mhc2Tag.Read(GetTag(IccSignatures.Mhc2));

    public bool VerifyProfileId()
    {
        var expected = IccProfileId.Compute(data);
        return data.AsSpan(84, 16).SequenceEqual(expected);
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(36)) != IccSignatures.AcspSignature)
        {
            errors.Add("Missing 'acsp' signature.");
        }

        if (DeviceClass != IccSignatures.DisplayClass)
        {
            errors.Add("Profile class is not 'mntr'.");
        }

        if (ColorSpace != IccSignatures.RgbColorSpace)
        {
            errors.Add("Data color space is not RGB.");
        }

        if (Pcs != IccSignatures.XyzPcs)
        {
            errors.Add("PCS is not XYZ.");
        }

        foreach (var signature in RequiredTags)
        {
            if (!HasTag(signature))
            {
                errors.Add($"Missing required tag {IccSignatures.ToSignatureString(signature)}.");
            }
        }

        if (!VerifyProfileId())
        {
            errors.Add("Profile ID does not match the profile contents.");
        }

        var whitePoint = ReadXyz(IccSignatures.MediaWhitePoint);
        if (!whitePoint.IsApproximatelyEqual(Colorimetry.D50, 1e-4))
        {
            errors.Add("Media white point is not D50.");
        }

        var luminance = ReadXyz(IccSignatures.Luminance);
        if (luminance.Y <= 0)
        {
            errors.Add("Luminance tag is not positive.");
        }

        var mhc2 = ReadMhc2();
        if (mhc2.MaxLuminanceNits <= 0 || mhc2.MinLuminanceNits < 0)
        {
            errors.Add("MHC2 luminance values are invalid.");
        }

        return errors;
    }

    private static string ReadMluc(byte[] tag)
    {
        if (tag.Length < 28)
        {
            throw new InvalidDataException("mluc tag is too short.");
        }

        var type = BinaryPrimitives.ReadUInt32BigEndian(tag);
        if (type != IccSignatures.MultiLocalizedUnicodeType)
        {
            throw new InvalidDataException("Description tag is not mluc.");
        }

        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(tag.AsSpan(8));
        if (count < 1)
        {
            return string.Empty;
        }

        var length = (int)BinaryPrimitives.ReadUInt32BigEndian(tag.AsSpan(20));
        var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(tag.AsSpan(24));
        if (offset < 0 || length < 0 || offset + length > tag.Length)
        {
            throw new InvalidDataException("mluc string is outside the tag.");
        }

        return Encoding.BigEndianUnicode.GetString(tag, offset, length);
    }

    private static double ReadS15Fixed16(byte[] source, int offset) =>
        BinaryPrimitives.ReadInt32BigEndian(source.AsSpan(offset)) / 65536.0;
}
