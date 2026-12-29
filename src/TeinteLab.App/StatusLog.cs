using System.Globalization;

namespace TeinteLab.App;

/// <summary>Timestamped status messages, newest first.</summary>
internal sealed class StatusLog
{
    private const int MaxEntries = 100;

    private readonly List<(DateTime Time, string Message)> _entries = new();

    /// <summary>
    /// Adds a message. Repeating the latest one only refreshes its time: some
    /// are raised again on every slider move.
    /// </summary>
    public void Add(DateTime time, string message)
    {
        if (_entries.Count > 0 && string.Equals(_entries[0].Message, message, StringComparison.Ordinal))
        {
            _entries.RemoveAt(0);
        }

        _entries.Insert(0, (time, message));
        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(MaxEntries);
        }
    }

    public override string ToString() => string.Join(
        Environment.NewLine,
        _entries.Select(entry =>
            $"{entry.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}  {entry.Message}"));
}
