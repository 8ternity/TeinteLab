namespace TeinteLab.Windows.Interop;

internal static unsafe class NativeString
{
    /// <summary>Reads a null-terminated fixed-size UTF-16 buffer.</summary>
    internal static string Read(char* buffer, int capacity)
    {
        var span = new ReadOnlySpan<char>(buffer, capacity);
        var terminator = span.IndexOf('\0');
        return terminator >= 0 ? new string(span[..terminator]) : new string(span);
    }
}
