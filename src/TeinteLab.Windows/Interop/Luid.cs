using System.Globalization;
using System.Runtime.InteropServices;

namespace TeinteLab.Windows.Interop;

/// <summary>Locally unique identifier, identical to the Win32 <c>LUID</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Luid
{
    public uint LowPart;
    public int HighPart;

    public readonly long ToInt64() => ((long)HighPart << 32) | LowPart;

    public static Luid FromInt64(long value) => new()
    {
        LowPart = (uint)(value & 0xFFFFFFFF),
        HighPart = (int)(value >> 32),
    };

    public override readonly string ToString() =>
        ToInt64().ToString("X16", CultureInfo.InvariantCulture);
}
