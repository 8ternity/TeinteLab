using System.Buffers.Binary;
using TeinteLab.Color;

namespace TeinteLab.Icc;

/// <summary>
/// The private MHC2 tag: an XYZ-to-XYZ matrix and three 1D regamma LUTs.
/// All arrays are optional; null means an identity transform for that stage.
/// </summary>
public sealed record Mhc2Tag
{
    public const int MaximumLutEntryCount = 4096;

    public double MinLuminanceNits { get; init; } = 0.1;

    public double MaxLuminanceNits { get; init; } = 200.0;

    /// <summary>XYZ-to-XYZ adjustment matrix. Null means identity.</summary>
    public Mat3? Matrix { get; init; }

    /// <summary>Three encoded-to-encoded LUTs. Null means a two-entry identity LUT.</summary>
    public IReadOnlyList<double[]>? Luts { get; init; }

    public static Mhc2Tag CreateNeutral(double maxLuminanceNits = 200.0, double minLuminanceNits = 0.1) => new()
    {
        MaxLuminanceNits = maxLuminanceNits,
        MinLuminanceNits = minLuminanceNits,
    };

    public static Mhc2Tag FromAdjustments(
        AdjustmentSettings settings,
        double maxLuminanceNits = 200.0,
        double minLuminanceNits = 0.1,
        int lutEntryCount = CurveBuilder.DefaultEntryCount)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var matrix = MatrixBuilder.BuildMhc2Matrix(settings);
        var luts = CurveBuilder.BuildRgbLuts(settings, lutEntryCount);

        return new Mhc2Tag
        {
            MinLuminanceNits = minLuminanceNits,
            MaxLuminanceNits = maxLuminanceNits,
            Matrix = matrix.IsApproximatelyEqual(Mat3.Identity) ? null : matrix,
            Luts = luts.All(channel => IsIdentityCurve(channel)) ? null : luts,
        };
    }

    public byte[] ToByteArray()
    {
        var luts = NormalizeLuts();
        var entryCount = luts[0].Length;
        var matrix = Matrix ?? Mat3.Identity;

        const int headerSize = 36;
        const int matrixSize = 48;
        const int lutHeaderSize = 8;

        var lut0Offset = headerSize + matrixSize;
        var lut1Offset = lut0Offset + lutHeaderSize + (entryCount * 4);
        var lut2Offset = lut1Offset + lutHeaderSize + (entryCount * 4);

        using var writer = new BigEndianWriter();
        writer.WriteSignature(IccSignatures.Mhc2);
        writer.WriteUInt32(0);
        writer.WriteUInt32((uint)entryCount);
        writer.WriteS15Fixed16(MinLuminanceNits);
        writer.WriteS15Fixed16(MaxLuminanceNits);
        writer.WriteUInt32(headerSize);
        writer.WriteUInt32((uint)lut0Offset);
        writer.WriteUInt32((uint)lut1Offset);
        writer.WriteUInt32((uint)lut2Offset);

        // Always store the 3x4 matrix, even when it is identity. This keeps the
        // declared LUT offsets stable and matches profiles produced by Windows tools.
        for (var row = 0; row < 3; row++)
        {
            var values = matrix.Row(row);
            writer.WriteS15Fixed16(values.X);
            writer.WriteS15Fixed16(values.Y);
            writer.WriteS15Fixed16(values.Z);
            writer.WriteS15Fixed16(0.0);
        }

        foreach (var channel in luts)
        {
            writer.WriteSignature(IccSignatures.S15Fixed16ArrayType);
            writer.WriteUInt32(0);
            foreach (var value in channel)
            {
                writer.WriteS15Fixed16(value);
            }
        }

        return writer.ToArray();
    }

    public static Mhc2Tag Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < 36)
        {
            throw new InvalidDataException("MHC2 tag is too short.");
        }

        var signature = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (signature != IccSignatures.Mhc2)
        {
            throw new InvalidDataException($"Unexpected MHC2 signature 0x{signature:X8}.");
        }

        var entryCount = (int)BinaryPrimitives.ReadUInt32BigEndian(data[8..]);
        var minLuminance = ReadS15Fixed16(data, 12);
        var maxLuminance = ReadS15Fixed16(data, 16);
        var matrixOffset = (int)BinaryPrimitives.ReadUInt32BigEndian(data[20..]);
        var lut0Offset = (int)BinaryPrimitives.ReadUInt32BigEndian(data[24..]);
        var lut1Offset = (int)BinaryPrimitives.ReadUInt32BigEndian(data[28..]);
        var lut2Offset = (int)BinaryPrimitives.ReadUInt32BigEndian(data[32..]);

        Mat3? matrix = null;
        if (matrixOffset != 0)
        {
            if (matrixOffset + 48 > data.Length)
            {
                throw new InvalidDataException("MHC2 matrix offset is outside the tag.");
            }

            matrix = new Mat3(
                ReadS15Fixed16(data, matrixOffset),
                ReadS15Fixed16(data, matrixOffset + 4),
                ReadS15Fixed16(data, matrixOffset + 8),
                ReadS15Fixed16(data, matrixOffset + 16),
                ReadS15Fixed16(data, matrixOffset + 20),
                ReadS15Fixed16(data, matrixOffset + 24),
                ReadS15Fixed16(data, matrixOffset + 32),
                ReadS15Fixed16(data, matrixOffset + 36),
                ReadS15Fixed16(data, matrixOffset + 40));
        }

        double[][]? luts = null;
        if (entryCount > 0)
        {
            luts =
            [
                ReadLut(data, lut0Offset, entryCount),
                ReadLut(data, lut1Offset, entryCount),
                ReadLut(data, lut2Offset, entryCount),
            ];
        }

        return new Mhc2Tag
        {
            MinLuminanceNits = minLuminance,
            MaxLuminanceNits = maxLuminance,
            Matrix = matrix,
            Luts = luts,
        };
    }

    private double[][] NormalizeLuts()
    {
        if (Luts is null)
        {
            return
            [
                [0.0, 1.0],
                [0.0, 1.0],
                [0.0, 1.0],
            ];
        }

        if (Luts.Count != 3)
        {
            throw new InvalidOperationException("MHC2 requires exactly three LUT channels.");
        }

        var entryCount = Luts[0].Length;
        if (entryCount < 2 || entryCount > MaximumLutEntryCount)
        {
            throw new InvalidOperationException($"MHC2 LUT entry count must be between 2 and {MaximumLutEntryCount}.");
        }

        if (Luts.Any(channel => channel.Length != entryCount))
        {
            throw new InvalidOperationException("All MHC2 LUT channels must have the same length.");
        }

        return Luts.Select(channel => channel.Select(value => Math.Clamp(value, 0.0, 1.0)).ToArray()).ToArray();
    }

    private static double[] ReadLut(ReadOnlySpan<byte> data, int offset, int entryCount)
    {
        if (offset + 8 + (entryCount * 4) > data.Length)
        {
            throw new InvalidDataException("MHC2 LUT is outside the tag.");
        }

        var type = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
        if (type != IccSignatures.S15Fixed16ArrayType)
        {
            throw new InvalidDataException($"Unexpected MHC2 LUT type 0x{type:X8}.");
        }

        var values = new double[entryCount];
        for (var i = 0; i < entryCount; i++)
        {
            values[i] = ReadS15Fixed16(data, offset + 8 + (i * 4));
        }

        return values;
    }

    private static double ReadS15Fixed16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadInt32BigEndian(data[offset..]) / 65536.0;

    private static bool IsIdentityCurve(double[] curve)
    {
        if (curve.Length < 2)
        {
            return false;
        }

        for (var i = 0; i < curve.Length; i++)
        {
            var expected = i / (double)(curve.Length - 1);
            if (Math.Abs(curve[i] - expected) > 1e-9)
            {
                return false;
            }
        }

        return true;
    }
}
