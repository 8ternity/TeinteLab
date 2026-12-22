using TeinteLab.Color;
using TeinteLab.Icc;
using Xunit;

namespace TeinteLab.Icc.Tests;

public sealed class Mhc2TagTests
{
    [Fact]
    public void NeutralTagWritesIdentityMatrixAndTwoEntryLuts()
    {
        var tag = Mhc2Tag.CreateNeutral(250.0, 0.2);

        var bytes = tag.ToByteArray();
        var parsed = Mhc2Tag.Read(bytes);

        Assert.Equal(2, parsed.Luts![0].Length);
        Assert.Equal(0.0, parsed.Luts[0][0]);
        Assert.Equal(1.0, parsed.Luts[0][1]);
        Assert.Equal(250.0, parsed.MaxLuminanceNits, 4);
        Assert.Equal(0.2, parsed.MinLuminanceNits, 4);
        Assert.True(parsed.Matrix!.Value.IsApproximatelyEqual(Mat3.Identity, 1e-6));
    }

    [Fact]
    public void TagLayoutUsesDocumentedOffsets()
    {
        const int entryCount = 16;
        var luts = new double[3][];
        for (var channel = 0; channel < 3; channel++)
        {
            luts[channel] = Enumerable.Range(0, entryCount)
                .Select(i => i / (double)(entryCount - 1))
                .ToArray();
        }

        var bytes = new Mhc2Tag { Luts = luts }.ToByteArray();

        Assert.Equal(84 + (3 * (8 + (entryCount * 4))), bytes.Length);
        Assert.Equal(36u, ReadUInt32(bytes, 20));
        Assert.Equal(84u, ReadUInt32(bytes, 24));
        Assert.Equal(84u + 8 + (entryCount * 4), ReadUInt32(bytes, 28));
        Assert.Equal(84u + (2 * (8 + (entryCount * 4))), ReadUInt32(bytes, 32));
    }

    [Fact]
    public void MatrixAndLutsRoundTrip()
    {
        var matrix = new Mat3(
            0.98, 0.01, 0.0,
            0.0, 1.02, -0.01,
            -0.02, 0.0, 0.99);
        var luts = new[]
        {
            new[] { 0.0, 0.2, 0.7, 1.0 },
            new[] { 0.0, 0.1, 0.6, 1.0 },
            new[] { 0.0, 0.3, 0.8, 1.0 },
        };

        var bytes = new Mhc2Tag
        {
            Matrix = matrix,
            Luts = luts,
            MinLuminanceNits = 0.5,
            MaxLuminanceNits = 400.0,
        }.ToByteArray();

        var parsed = Mhc2Tag.Read(bytes);

        Assert.True(parsed.Matrix!.Value.IsApproximatelyEqual(matrix, 1e-5));
        Assert.Equal(3, parsed.Luts!.Count);
        for (var channel = 0; channel < 3; channel++)
        {
            for (var i = 0; i < luts[channel].Length; i++)
            {
                Assert.InRange(parsed.Luts[channel][i], luts[channel][i] - 1e-4, luts[channel][i] + 1e-4);
            }
        }
    }

    [Fact]
    public void FromAdjustmentsBuildsProfileTransform()
    {
        var settings = AdjustmentSettings.Neutral with
        {
            Saturation = 1.2,
            Brightness = 0.1,
        };

        var tag = Mhc2Tag.FromAdjustments(settings, 300.0, 0.1, 4096);
        var parsed = Mhc2Tag.Read(tag.ToByteArray());

        Assert.NotNull(parsed.Matrix);
        Assert.False(parsed.Matrix!.Value.IsApproximatelyEqual(Mat3.Identity, 1e-6));
        Assert.Equal(3, parsed.Luts!.Count);
        Assert.Equal(4096, parsed.Luts[0].Length);
        Assert.Equal(0.0, parsed.Luts[0][0], 5);
        Assert.Equal(1.0, parsed.Luts[0][^1], 5);
    }

    [Fact]
    public void InvalidLutCountIsRejected()
    {
        var tag = new Mhc2Tag
        {
            Luts = [new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 }],
        };

        Assert.Throws<InvalidOperationException>(() => tag.ToByteArray());
    }

    private static uint ReadUInt32(byte[] bytes, int offset) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset));
}
