using System.Globalization;

namespace TeinteLab.Windows.Displays;

/// <summary>
/// Stable identity of an active display path: the target adapter LUID and the
/// VidPn source identifier. This is the pair expected by the Windows Color
/// System display association APIs.
/// </summary>
public readonly record struct DisplayId(long AdapterLuid, uint SourceId)
{
    public override string ToString() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{AdapterLuid:X16}:{SourceId}");
}
