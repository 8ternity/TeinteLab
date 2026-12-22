using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;

namespace TeinteLab.Windows.Safety;

/// <summary>Outcome of replaying pending journal entries.</summary>
public sealed record RestoreReport(int RestoredCount, int FailedCount, IReadOnlyList<string> Errors);

/// <summary>
/// Applies display profile changes through the journal so every operation can
/// be undone, including after a crash or a forced shutdown.
/// </summary>
public sealed class SafetyService
{
    private readonly SafetyJournal journal;
    private readonly ColorProfileService profiles;

    public SafetyService(SafetyJournal journal, ColorProfileService profiles)
    {
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(profiles);

        this.journal = journal;
        this.profiles = profiles;
    }

    /// <summary>Delay before an unconfirmed change is automatically reverted.</summary>
    public static TimeSpan ConfirmationDelay => TimeSpan.FromSeconds(15);

    /// <summary>
    /// Associates a profile with a display, records the previous state first and
    /// verifies the result. Any failure restores the previous association.
    /// </summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A failed profile change must always attempt to restore the previous state before rethrowing.")]
    public JournalEntry ApplyProfile(
        DisplayInfo display,
        string profileName,
        ProfileScope scope = ProfileScope.CurrentUser,
        ProfileSubtype subtype = ProfileSubtype.StandardDisplayColorMode,
        bool advancedColor = false)
    {
        ArgumentNullException.ThrowIfNull(display);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);

        var previous = profiles.GetDefaultProfile(display.Id, scope, subtype);
        var entry = new JournalEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            Operation = "associate",
            Display = display.Id,
            Scope = scope,
            Subtype = subtype,
            PreviousProfile = previous,
            AppliedProfile = profileName,
            WasAdvancedColor = advancedColor,
            Timestamp = DateTimeOffset.UtcNow,
        };

        journal.Add(entry);

        try
        {
            profiles.Associate(display.Id, profileName, scope, setAsDefault: true, advancedColor);
            profiles.SetDefault(display.Id, profileName, scope, subtype);
            VerifyDefault(display.Id, profileName, scope, subtype);
        }
        catch
        {
            TryRestore(entry);
            journal.Discard(entry.Id);
            throw;
        }

        journal.Complete(entry.Id);
        return entry;
    }

    /// <summary>Removes a profile association, journaling the previous state.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A failed profile change must always attempt to restore the previous state before rethrowing.")]
    public JournalEntry RemoveProfile(
        DisplayInfo display,
        string profileName,
        ProfileScope scope = ProfileScope.CurrentUser,
        ProfileSubtype subtype = ProfileSubtype.StandardDisplayColorMode,
        bool advancedColor = false)
    {
        ArgumentNullException.ThrowIfNull(display);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);

        var previous = profiles.GetDefaultProfile(display.Id, scope, subtype);
        var entry = new JournalEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            Operation = "disassociate",
            Display = display.Id,
            Scope = scope,
            Subtype = subtype,
            PreviousProfile = previous,
            AppliedProfile = profileName,
            WasAdvancedColor = advancedColor,
            Timestamp = DateTimeOffset.UtcNow,
        };

        journal.Add(entry);

        try
        {
            profiles.Disassociate(display.Id, profileName, scope, advancedColor);
        }
        catch
        {
            TryRestore(entry);
            journal.Discard(entry.Id);
            throw;
        }

        journal.Complete(entry.Id);
        return entry;
    }

    /// <summary>
    /// Replays every pending journal entry. Used at startup after a crash and by
    /// the emergency shortcut. Entries that cannot be replayed stay pending.
    /// </summary>
    public RestoreReport RestorePending()
    {
        var pending = journal.GetPending();
        var errors = new List<string>();
        var restored = 0;

        foreach (var entry in pending)
        {
            try
            {
                Restore(entry);
                journal.Complete(entry.Id);
                restored++;
            }
            catch (InvalidOperationException ex)
            {
                errors.Add(Describe(entry, ex));
            }
            catch (Win32Exception ex)
            {
                errors.Add(Describe(entry, ex));
            }
            catch (IOException ex)
            {
                errors.Add(Describe(entry, ex));
            }
            catch (UnauthorizedAccessException ex)
            {
                errors.Add(Describe(entry, ex));
            }
        }

        return new RestoreReport(restored, errors.Count, errors);
    }

    /// <summary>Reverts a single journal entry.</summary>
    public void Restore(JournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (!string.IsNullOrEmpty(entry.PreviousProfile))
        {
            profiles.Associate(
                entry.Display,
                entry.PreviousProfile,
                entry.Scope,
                setAsDefault: true,
                entry.WasAdvancedColor);

            profiles.SetDefault(entry.Display, entry.PreviousProfile, entry.Scope, entry.Subtype);
            return;
        }

        if (!string.IsNullOrEmpty(entry.AppliedProfile))
        {
            profiles.Disassociate(entry.Display, entry.AppliedProfile, entry.Scope, entry.WasAdvancedColor);
        }
    }

    private void VerifyDefault(
        DisplayId display,
        string expected,
        ProfileScope scope,
        ProfileSubtype subtype)
    {
        var actual = profiles.GetDefaultProfile(display, scope, subtype);
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Windows did not apply the profile '{expected}' to display {display} (current: '{actual}').");
        }
    }

    private void TryRestore(JournalEntry entry)
    {
        try
        {
            Restore(entry);
        }
        catch (InvalidOperationException)
        {
            // The original association is already gone; nothing else can be done.
        }
        catch (Win32Exception)
        {
            // Same as above: keep the failure that triggered the rollback.
        }
    }

    private static string Describe(JournalEntry entry, Exception exception) =>
        $"Could not restore display {entry.Display}: {exception.Message}";
}
