using System.Buffers.Binary;

namespace TeinteLab.Icc;

/// <summary>Small big-endian writer used to lay out ICC structures.</summary>
internal sealed class BigEndianWriter : IDisposable
{
    private readonly MemoryStream stream = new();

    public void Dispose() => stream.Dispose();

    public long Position => stream.Position;

    public void WriteByte(byte value) => stream.WriteByte(value);

    public void WriteUInt16(ushort value)
    {
        Span<byte> buffer = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public void WriteUInt32(uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public void WriteInt32(int value) => WriteUInt32(unchecked((uint)value));

    public void WriteUInt64(ulong value)
    {
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(buffer, value);
        stream.Write(buffer);
    }

    public void WriteSignature(uint signature) => WriteUInt32(signature);

    public void WriteS15Fixed16(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "ICC s15Fixed16 values must be finite.");
        }

        var scaled = Math.Round(value * 65536.0, MidpointRounding.AwayFromZero);
        if (scaled > int.MaxValue || scaled < int.MinValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Value does not fit in s15Fixed16.");
        }

        WriteInt32((int)scaled);
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes) => stream.Write(bytes);

    public void WriteZeros(int count)
    {
        for (var i = 0; i < count; i++)
        {
            stream.WriteByte(0);
        }
    }

    public byte[] ToArray() => stream.ToArray();
}
