using TeinteLab.Icc;
using Xunit;

namespace TeinteLab.Icc.Tests;

public sealed class IccProfileReaderTests
{
    [Fact]
    public void TruncatedProfileIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => new IccProfileReader(new byte[64]));
    }

    [Fact]
    public void MismatchedDeclaredSizeIsRejected()
    {
        var bytes = IccProfileBuilder.BuildNeutral("Size mismatch");
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes, 0);

        Assert.Throws<InvalidDataException>(() => new IccProfileReader(bytes));
    }

    [Fact]
    public void MissingTagThrows()
    {
        var reader = new IccProfileReader(IccProfileBuilder.BuildNeutral("Missing tag"));

        Assert.Throws<KeyNotFoundException>(() => reader.GetTag(0x6E6F6E65));
    }

    [Fact]
    public void CorruptedProfileIdIsDetected()
    {
        var bytes = IccProfileBuilder.BuildNeutral("Corrupted id");
        bytes[84] ^= 0xFF;

        var reader = new IccProfileReader(bytes);

        Assert.False(reader.VerifyProfileId());
        Assert.Contains(reader.Validate(), error => error.Contains("Profile ID", StringComparison.Ordinal));
    }
}
