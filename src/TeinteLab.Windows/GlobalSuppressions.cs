using System.Diagnostics.CodeAnalysis;

// DisplayService and ColorProfileService are injected as services. Keeping their
// members virtual-free but instance-bound lets tests substitute fakes and lets
// the app add per-instance configuration without changing call sites.
[assembly: SuppressMessage(
    "Performance",
    "CA1822:Mark members as static",
    Justification = "Injected services intentionally expose instance members for substitution and future configuration.",
    Scope = "type",
    Target = "~T:TeinteLab.Windows.Displays.DisplayService")]

[assembly: SuppressMessage(
    "Performance",
    "CA1822:Mark members as static",
    Justification = "Injected services intentionally expose instance members for substitution and future configuration.",
    Scope = "type",
    Target = "~T:TeinteLab.Windows.Profiles.ColorProfileService")]
