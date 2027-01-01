# TeinteLab

A tool for creating and managing ICC color-correction profiles for Windows 11.

Adjust your display's color in real time and easily create custom ICC profiles to suit your preferences. Each profile is generated from your adjustments and can be associated with a specific game or application.

Some games are too dark, poorly optimized, or deliver a disappointing visual experience? Take control of your visual experience! Adjust colors, brightness, contrast, and overall rendering, then save your settings as Windows ICC profiles.

Simple, fast and intuitive:

- Create different ICC color-correction profiles.
- Adjust the color rendering in real time.
- Generate and save an ICC profile for each game or application.
- Find your custom settings easily.
- Switch from one ICC profile to another in just 2 clicks.
- A display that reflects you. One ICC profile for every experience.

## How it works

TeinteLab generates an ICC profile containing an **MHC2** tag (XYZ→XYZ matrix
plus per-channel 1D curves), installs it in the system and associates it with
the display you chose. The GPU / driver then applies the correction, so:

- the adjustment survives closing the app and rebooting;
- it applies to all applications, including those that are not
  "color-managed";
- each display keeps its own profiles, independently of the others.

While editing, an in-app preview (before/after swatches plus a tone curve)
reflects the adjustments in real time, and — when the profile is active — a
live gamma ramp (`SetDeviceGammaRamp`) makes the physical display follow the
sliders as you drag them.

## Features

### "Basic" tab

- Brightness, contrast, shadows, highlights (−100% to +100%)
- Color temperature (4000 K to 9300 K) and tint (−100 to +100)
- Saturation (0 to 200%)

### "Advanced" tab

- Black level (0 to 10%) and white level (90 to 100%), gamma (1.0 to 3.5)
- Per-channel R / G / B gains (0.5 to 1.0)
- Vibrance (−100 to +100) and sharpness (0 to 100) — see "Current limitations"

### Profiles

- Multiple profiles per display, with a default profile created
  automatically on first launch.
- **Save as…**: updates the selected profile (same ICC file, so the Windows
  association is preserved) or creates a new one under a name you choose.
  Overwriting an existing profile is possible as soon as the adjustments
  have changed.
- **Activate**: associates the selected profile with the display. If the
  profile does not have an ICC file yet (the case for the default profile on
  a fresh install), the button becomes **"Create and activate"**: it builds
  the ICC file from the current adjustments and then associates it.
- **Delete** (Options tab): deletes any TeinteLab profile, with double
  confirmation.

### Displays

- Multi-display selection, with an **Identify** button that shows a number
  full-screen on the chosen monitor.
- Each display has its own profile folder.

### Options

- Interface language: **Français / English**. Follows Windows (English when Windows is in another
  language) until you choose one in Options; the choice is remembered.
- Profile deletion.

## Installation

Download `TeinteLab-Setup-<version>.exe` (see the releases) and run it.
The installer (Inno Setup 6) is **per-user**: no administrator rights are
required, and it installs into `%LocalAppData%\Programs\TeinteLab`.

To upgrade: simply install the new setup over the previous one. The
installation's stable identity makes the new executable replace the old one
in place, and **no user data is touched**: profiles, preferences and ICC
associations live outside the install directory (see below). Uninstalling
removes only the program itself.

> The setup is not signed yet: Windows SmartScreen may show a warning the
> first time ("More info" → "Run anyway").

## User data

| Data | Location |
|---|---|
| Profiles (JSON + `TeinteLab_*.icc` files) | `%APPDATA%\TeinteLab\profiles` |
| Preferences (language) | `%LocalAppData%\TeinteLab\preferences.json` |
| Association safety journal | `%LocalAppData%\TeinteLab\journal` |

## Building

Prerequisites: .NET SDK 8.0.419 (see `global.json`) and Windows 11 (build
targets `net8.0-windows10.0.22621.0`). Clone locally: the Windows App SDK
rejects UNC paths.

```powershell
# Publish the executable (single-file, self-contained)
dotnet publish src\TeinteLab.App\TeinteLab.App.csproj -c Release

# Build the installer (Inno Setup 6 required)
.\installer\build-installer.ps1
```

The installer script reads the version from the `.csproj` and produces
`dist\TeinteLab-Setup-<version>.exe`. See
[`installer/README.md`](installer/README.md) for details.

## Tests

```powershell
dotnet test tests\TeinteLab.Color.Tests\TeinteLab.Color.Tests.csproj   -c Release
dotnet test tests\TeinteLab.Icc.Tests\TeinteLab.Icc.Tests.csproj       -c Release
dotnet test tests\TeinteLab.Windows.Tests\TeinteLab.Windows.Tests.csproj -c Release
```

## Architecture

| Project | Role |
|---|---|
| `src/TeinteLab.App` | WinUI 3 (Windows App SDK) interface, unpackaged, single-file |
| `src/TeinteLab.Color` | Adjustment model and color math (curves, matrices, gamma ramp) |
| `src/TeinteLab.Icc` | ICC profile generation and reading, MHC2 tag |
| `src/TeinteLab.Windows` | Windows access: displays, ICC profiles, gamma ramp, safety journal |
| `tests/` | Unit tests (Color, Icc, Windows) |

## Current limitations

- **No probe-based calibration**: visual adjustment only.
- **Vibrance and sharpness** are stored in the profile but are not yet
  applied: there is no "active filter" layer (overlay / shader) yet. Only
  profile-layer adjustments (light, color, levels, gains) are written to the
  ICC and applied live.
- **Live preview on the physical display** depends on the driver. A driver
  may refuse the gamma ramp (for example in HDR mode) or ignore system
  adjustments (NVIDIA "Reference" mode); the in-app preview and application
  via the ICC profile still work.
- **Unsigned installer** (see above).
