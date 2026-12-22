using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;

namespace TeinteLab.Windows.Safety;

/// <summary>
/// One reversible display profile operation. Entries are written to disk before
/// the change is applied so a crash or forced reboot can be recovered.
/// </summary>
public sealed record JournalEntry
{
    public required string Id { get; init; }

    public required string Operation { get; init; }

    public required DisplayId Display { get; init; }

    public required ProfileScope Scope { get; init; }

    public required ProfileSubtype Subtype { get; init; }

    public string? PreviousProfile { get; init; }

    public string? AppliedProfile { get; init; }

    public bool WasAdvancedColor { get; init; }

    public DateTimeOffset Timestamp { get; init; }
}
