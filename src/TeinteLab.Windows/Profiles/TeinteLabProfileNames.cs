namespace TeinteLab.Windows.Profiles;

/// <summary>
/// Identifies ICC files written by TeinteLab, across naming schemes: current
/// <c>TeinteLab_&lt;monitor-hash&gt;_&lt;name&gt;.icc</c>, legacy
/// <c>TeinteLab_&lt;LUID&gt;_&lt;source&gt;.icc</c> and the older
/// <c>TeinteLab-5500K.icc</c>.
/// </summary>
public static class TeinteLabProfileNames
{
    /// <summary>True when <paramref name="fileName"/> names a TeinteLab ICC file.</summary>
    public static bool IsTeinteLabProfile(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && fileName.StartsWith("TeinteLab", StringComparison.OrdinalIgnoreCase)
        && fileName.EndsWith(".icc", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the TeinteLab associations in <paramref name="associated"/> that
    /// are not <paramref name="targetProfile"/>: stale entries left behind by
    /// earlier activations or saves. Foreign profiles (sRGB, vendor
    /// calibrations) are never returned, and the result is de-duplicated.
    /// </summary>
    public static IReadOnlyList<string> GetStaleAssociations(
        IEnumerable<string> associated,
        string targetProfile)
    {
        ArgumentNullException.ThrowIfNull(associated);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetProfile);

        var stale = new List<string>();
        foreach (var name in associated)
        {
            if (string.IsNullOrWhiteSpace(name)
                || string.Equals(name, targetProfile, StringComparison.OrdinalIgnoreCase)
                || !IsTeinteLabProfile(name)
                || stale.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            stale.Add(name);
        }

        return stale;
    }
}
