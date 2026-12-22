using System.Text.Json;

namespace TeinteLab.Windows.Safety;

/// <summary>
/// Durable write-ahead journal for display profile changes. Pending entries
/// describe an operation that has not been confirmed yet; committed entries are
/// appended to a human-readable history file.
/// </summary>
public sealed class SafetyJournal
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public SafetyJournal(string? directory = null)
    {
        DirectoryPath = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TeinteLab",
            "journal");

        Directory.CreateDirectory(DirectoryPath);
    }

    public string DirectoryPath { get; }

    /// <summary>Writes a pending entry and returns its identifier.</summary>
    public string Add(JournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var id = string.IsNullOrEmpty(entry.Id) ? Guid.NewGuid().ToString("N") : entry.Id;
        var stored = entry with { Id = id };
        var path = GetPendingPath(id);
        var json = JsonSerializer.Serialize(stored, JsonOptions);

        // Write through a temporary file so a crash cannot leave a half entry.
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, overwrite: true);

        return id;
    }

    /// <summary>Returns pending entries, oldest first.</summary>
    public IReadOnlyList<JournalEntry> GetPending()
    {
        var entries = new List<JournalEntry>();

        foreach (var path in Directory.EnumerateFiles(DirectoryPath, "*.pending.json"))
        {
            try
            {
                var entry = JsonSerializer.Deserialize<JournalEntry>(File.ReadAllText(path), JsonOptions);
                if (entry is not null)
                {
                    entries.Add(entry);
                }
            }
            catch (JsonException)
            {
                // A malformed entry cannot be replayed. Keep the file for diagnosis.
            }
            catch (IOException)
            {
                // The file may be locked by another instance; retry on the next run.
            }
        }

        entries.Sort((left, right) => left.Timestamp.CompareTo(right.Timestamp));
        return entries;
    }

    /// <summary>Marks an entry as applied and moves it to the history file.</summary>
    public void Complete(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        var path = GetPendingPath(id);
        if (!File.Exists(path))
        {
            return;
        }

        var entry = JsonSerializer.Deserialize<JournalEntry>(File.ReadAllText(path), JsonOptions);
        if (entry is not null)
        {
            AppendHistory(entry);
        }

        File.Delete(path);
    }

    /// <summary>Deletes a pending entry without committing it.</summary>
    public void Discard(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        File.Delete(GetPendingPath(id));
    }

    /// <summary>Number of operations that still need recovery.</summary>
    public int CountPending() => GetPending().Count;

    private string GetPendingPath(string id) =>
        Path.Combine(DirectoryPath, id + ".pending.json");

    private void AppendHistory(JournalEntry entry)
    {
        var line = JsonSerializer.Serialize(entry, JsonOptions)
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);

        var path = Path.Combine(DirectoryPath, "history.jsonl");
        File.AppendAllText(path, line + Environment.NewLine);
    }
}
