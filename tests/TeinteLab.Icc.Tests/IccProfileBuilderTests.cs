using System.Buffers.Binary;
using TeinteLab.Color;
using TeinteLab.Icc;
using Xunit;

namespace TeinteLab.Icc.Tests;

public sealed class IccProfileBuilderTests
{
    private static readonly DateTimeOffset FixedTime = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NeutralProfileIsValidAndContainsAllRequiredTags()
    {
        var bytes = IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "TeinteLab Neutral",
            MaxLuminanceNits = 250.0,
            MinLuminanceNits = 0.2,
            CreationTime = FixedTime,
        });

        var reader = new IccProfileReader(bytes);

        Assert.Empty(reader.Validate());
        Assert.Equal("TeinteLab Neutral", reader.ReadDescription());
        Assert.Equal(IccSignatures.ProfileVersion430, reader.Version);
        Assert.Equal(IccSignatures.DisplayClass, reader.DeviceClass);
        Assert.Equal(IccSignatures.RgbColorSpace, reader.ColorSpace);
        Assert.Equal(IccSignatures.XyzPcs, reader.Pcs);
        Assert.True(reader.VerifyProfileId());
    }

    [Fact]
    public void HeaderAndTagTableAreWellFormed()
    {
        var bytes = IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "Structure",
            CreationTime = FixedTime,
        });

        Assert.Equal((uint)bytes.Length, BinaryPrimitives.ReadUInt32BigEndian(bytes));
        Assert.Equal(IccSignatures.AcspSignature, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(36)));
        Assert.Equal(2026, BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(24)));

        var tagCount = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(128));
        for (var i = 0; i < tagCount; i++)
        {
            var entry = 132 + (i * 12);
            var offset = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 4));
            var size = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 8));

            Assert.Equal(0u, offset % 4);
            Assert.True(offset + size <= bytes.Length);
        }
    }

    [Fact]
    public void WhitePointAndLuminanceMatchSpec()
    {
        var bytes = IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "Metadata",
            MaxLuminanceNits = 320.0,
            MinLuminanceNits = 0.05,
            CreationTime = FixedTime,
        });

        var reader = new IccProfileReader(bytes);
        var whitePoint = reader.ReadXyz(IccSignatures.MediaWhitePoint);
        var luminance = reader.ReadXyz(IccSignatures.Luminance);
        var mhc2 = reader.ReadMhc2();

        Assert.True(whitePoint.IsApproximatelyEqual(Colorimetry.D50, 1e-5));
        Assert.Equal(0.0, luminance.X, 5);
        Assert.Equal(320.0, luminance.Y, 4);
        Assert.Equal(0.0, luminance.Z, 5);
        Assert.Equal(320.0, mhc2.MaxLuminanceNits, 4);
        Assert.Equal(0.05, mhc2.MinLuminanceNits, 4);
    }

    [Fact]
    public void SameInputsProduceIdenticalProfiles()
    {
        var spec = new DisplayProfileSpec
        {
            Description = "Deterministic",
            CreationTime = FixedTime,
        };

        var first = IccProfileBuilder.Build(spec);
        var second = IccProfileBuilder.Build(spec);

        Assert.Equal(first, second);
    }

    [Fact]
    public void AdjustedProfileContainsNonIdentityMhc2()
    {
        var settings = AdjustmentSettings.Neutral with
        {
            TemperatureKelvin = 5000.0,
            Brightness = 0.15,
            Saturation = 1.1,
        };

        var bytes = IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "Adjusted",
            MaxLuminanceNits = 200.0,
            Mhc2 = Mhc2Tag.FromAdjustments(settings, 200.0, 0.1),
            CreationTime = FixedTime,
        });

        var reader = new IccProfileReader(bytes);
        var mhc2 = reader.ReadMhc2();

        Assert.Empty(reader.Validate());
        Assert.NotNull(mhc2.Matrix);
        Assert.False(mhc2.Matrix!.Value.IsApproximatelyEqual(Mat3.Identity, 1e-6));
        Assert.Equal(4096, mhc2.Luts![0].Length);
    }

    [Fact]
    public void DescriptionIsEncodedAsUtf16BigEndianMluc()
    {
        var bytes = IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "Écran 1 — TeinteLab",
            CreationTime = FixedTime,
        });

        var reader = new IccProfileReader(bytes);

        Assert.Equal("Écran 1 — TeinteLab", reader.ReadDescription());
    }

    [Fact]
    public void InvalidLuminanceIsRejected()
    {
        Assert.Throws<ArgumentException>(() => IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "Bad luminance",
            MaxLuminanceNits = 0.0,
        }));

        Assert.Throws<ArgumentException>(() => IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "Bad range",
            MinLuminanceNits = 300.0,
            MaxLuminanceNits = 200.0,
        }));
    }
}
