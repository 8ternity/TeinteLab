using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using TeinteLab.Color;
using TeinteLab.Icc;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;
using TeinteLab.Windows.Safety;
using Path = System.IO.Path;

namespace TeinteLab.App;

public sealed partial class MainWindow : Window
{
    private readonly DisplayService _displayService = new();
    private readonly ColorProfileService _profileService = new();
    private readonly ProfileStore _profileStore = new();
    private readonly SafetyService _safetyService;
    private readonly List<DisplayInfo> _displays = new();
    private DisplayInfo? _selectedDisplay;
    private AdjustmentSettings _settings = AdjustmentSettings.Neutral;
    private AdjustmentSettings _originalSettings = AdjustmentSettings.Neutral;
    private bool _initialized;
    private Brush? _curveBrush;
    private DispatcherQueueTimer? _liveUpdateTimer;
    private bool _liveUpdatePending;
    private bool _livePreviewBroken;

    // Profiles of the selected display: every saved look is one JSON + ICC
    // pair. The combo lets the user pick which one to edit and which one is
    // associated with the monitor.
    private List<SavedProfile> _profiles = new();
    private string _currentProfileKey = "default";
    private bool _suppressProfileEvents;

    // True only when the selected profile is the ICC file Windows currently
    // associates with the display. Live gamma-ramp updates are pushed only
    // in that case; selecting or editing any other profile updates the
    // in-app preview and sliders only.
    private bool _currentProfileIsActive;

    // Set once the inactive-profile preview hint has been shown for the
    // profile currently loaded, so dragging a slider does not overwrite the
    // status bar with the same message on every ValueChanged event.
    private bool _inactivePreviewHintShown;

    // One row per adjustment: header + exact numeric entry + slider. Rows are
    // created in code so every slider gets a live value readout.
    private readonly List<AdjustmentSliderRow> _rows = new();

    // Localization key for each row header, parallel to _rows, so a language
    // change can re-localize every header through AdjustmentSliderRow.Header.
    private readonly List<string> _rowHeaderKeys = new();

    // Guards SyncLanguageRadios against re-entering LanguageRadio_Checked
    // when IsChecked is assigned programmatically.
    private bool _updatingLanguageRadios;
    private AdjustmentSliderRow _brightnessRow = null!;
    private AdjustmentSliderRow _contrastRow = null!;
    private AdjustmentSliderRow _shadowsRow = null!;
    private AdjustmentSliderRow _highlightsRow = null!;
    private AdjustmentSliderRow _temperatureRow = null!;
    private AdjustmentSliderRow _tintRow = null!;
    private AdjustmentSliderRow _saturationRow = null!;
    private AdjustmentSliderRow _blackLevelRow = null!;
    private AdjustmentSliderRow _whiteLevelRow = null!;
    private AdjustmentSliderRow _gammaRow = null!;
    private AdjustmentSliderRow _gainRRow = null!;
    private AdjustmentSliderRow _gainGRow = null!;
    private AdjustmentSliderRow _gainBRow = null!;
    private AdjustmentSliderRow _vibranceRow = null!;
    private AdjustmentSliderRow _sharpnessRow = null!;

    public MainWindow()
    {
        _safetyService = new SafetyService(new SafetyJournal(), _profileService);

        InitializeComponent();

        // Version comes from the assembly metadata (InformationalVersion in
        // TeinteLab.App.csproj) so the title always matches the build.
        var informational = typeof(MainWindow).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = string.IsNullOrWhiteSpace(informational)
            ? "0.5.8"
            : informational.Split('+')[0];
        VersionText.Text = $"v{version}";

        // Restore the language saved in the Options pane before building the
        // rows, whose headers are localized at creation.
        Loc.SetLanguage(PreferencesStore.LoadLanguage());

        BuildAdjustmentRows();
        ApplyLocalizedTexts();

        // Event handlers are wired here instead of via XAML attributes. In a
        // single-file WinUI 3 build the XAML-generated event hookup corrupts the
        // XAML load (properties such as RangeBase.Minimum fail to assign).
        WireEvents();

        // Default selection: the Basic tab. Set in code rather than XAML to
        // keep the XAML load simple in a single-file WinUI 3 build.
        RootNav.SelectedItem = BasicNavItem;

        // Custom title bar: the system caption buttons overlay the right end
        // of TitleBarDrag, which is registered as the drag surface.
        try
        {
            AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
            SetTitleBar(TitleBarDrag);

            // The caption-button backgrounds default to opaque black when
            // content extends into the title bar, which hides the Mica
            // backdrop behind them. Make the resting/inactive states fully
            // transparent and the hover/pressed states translucent so the
            // backdrop shows through while feedback is preserved. Only the
            // button backgrounds honour the alpha channel; BackgroundColor
            // and ForegroundColor must be left at their system defaults.
            // The Close button keeps its system hover/pressed colours.
            AppWindow.TitleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            AppWindow.TitleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            AppWindow.TitleBar.ButtonHoverBackgroundColor =
                global::Windows.UI.Color.FromArgb(0x2E, 0x00, 0x00, 0x00);
            AppWindow.TitleBar.ButtonPressedBackgroundColor =
                global::Windows.UI.Color.FromArgb(0x59, 0x00, 0x00, 0x00);
        }
        catch
        {
            // Visual nicety only; the default caption buttons stay usable.
        }

        // Window/taskbar icon: the .ico is embedded as a resource and
        // extracted to a stable location, because single-file publish does
        // not deploy loose content files next to the executable.
        try
        {
            using var stream = System.Reflection.Assembly
                .GetExecutingAssembly()
                .GetManifestResourceStream("TeinteLab.Assets.TeinteLab.ico");
            if (stream is not null)
            {
                var directory = Path.Combine(Path.GetTempPath(), "TeinteLab");
                Directory.CreateDirectory(directory);
                var iconPath = Path.Combine(directory, "TeinteLab.ico");
                using (var file = File.Create(iconPath))
                {
                    stream.CopyTo(file);
                }

                AppWindow.SetIcon(iconPath);
            }
        }
        catch
        {
            // Visual nicety only; the exe icon still shows in Explorer.
        }

        Activated += OnActivated;
    }

    private void WireEvents()
    {
        DisplayCombo.SelectionChanged += DisplayCombo_SelectionChanged;
        ProfileCombo.SelectionChanged += ProfileCombo_SelectionChanged;
        ActivateProfileBtn.Click += ActivateProfileBtn_Click;
        IdentifyBtn.Click += IdentifyBtn_Click;
        ResetBtn.Click += ResetBtn_Click;
        CancelBtn.Click += CancelBtn_Click;
        SaveBtn.Click += SaveBtn_Click;

        RootNav.SelectionChanged += RootNav_SelectionChanged;
        FrenchRadio.Checked += LanguageRadio_Checked;
        EnglishRadio.Checked += LanguageRadio_Checked;
        DeleteCombo.SelectionChanged += DeleteCombo_SelectionChanged;
        DeleteProfileBtn.Click += DeleteProfileBtn_Click;
        Closed += MainWindow_Closed;

        // Every row raises ValueChanged when its slider or numeric entry changes.
        foreach (var row in _rows)
        {
            row.ValueChanged += Row_ValueChanged;
        }
    }

    /// <summary>
    /// Builds one <see cref="AdjustmentSliderRow"/> per adjustment and places it
    /// in the matching XAML container. Display units: tone and saturation rows
    /// work in percent (-100..+100, 0..200), the model stores fractions; the
    /// window converts on the way in and out.
    /// </summary>
    private void BuildAdjustmentRows()
    {
        // ----- Basic tab: light -----
        _brightnessRow = CreateToneRow("RowBrightness", LightRows);
        _contrastRow = CreateToneRow("RowContrast", LightRows);
        _shadowsRow = CreateToneRow("RowShadows", LightRows);
        _highlightsRow = CreateToneRow("RowHighlights", LightRows);

        // ----- Basic tab: colour -----
        _temperatureRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowTemperature"), 4000, 9300, 10, 100, 0, 10, 6500), ColorRows, "RowTemperature");
        _tintRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowTint"), -100, 100, 0.5, 5, 1, 0.5, 0), ColorRows, "RowTint");
        _saturationRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowSaturation"), 0, 200, 0.5, 5, 1, 0.5, 100), ColorRows, "RowSaturation");

        // ----- Advanced tab: levels -----
        _blackLevelRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowBlackLevel"), 0, 10, 0.1, 1, 1, 0.1, 0), LevelRows, "RowBlackLevel");
        _whiteLevelRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowWhiteLevel"), 90, 100, 0.1, 1, 1, 0.1, 100), LevelRows, "RowWhiteLevel");
        _gammaRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowGamma"), 1.0, 3.5, 0.005, 0.05, 3, 0.005, 2.2), LevelRows, "RowGamma");

        // ----- Advanced tab: channel gains -----
        _gainRRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowGainR"), 0.5, 1.0, 0.01, 0.05, 2, 0.01, 1.0), GainRows, "RowGainR");
        _gainGRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowGainG"), 0.5, 1.0, 0.01, 0.05, 2, 0.01, 1.0), GainRows, "RowGainG");
        _gainBRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowGainB"), 0.5, 1.0, 0.01, 0.05, 2, 0.01, 1.0), GainRows, "RowGainB");

        // ----- Advanced tab: filter -----
        _vibranceRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowVibrance"), -100, 100, 1, 5, 0, 1, 0), FilterRows, "RowVibrance");
        _sharpnessRow = AddRow(new AdjustmentSliderRow(Loc.Get("RowSharpness"), 0, 100, 1, 5, 0, 1, 0), FilterRows, "RowSharpness");
    }

    /// <summary>
    /// Adds a row to its container and to <see cref="_rows"/>, which is what
    /// <see cref="WireEvents"/> iterates to hook <c>ValueChanged</c>.
    /// </summary>
    private AdjustmentSliderRow AddRow(AdjustmentSliderRow row, StackPanel container, string headerKey)
    {
        _rows.Add(row);
        _rowHeaderKeys.Add(headerKey);
        container.Children.Add(row);
        return row;
    }

    /// <summary>
    /// A tone row: -100 %..+100 % on screen, 0.5 % arrow steps, 5 % page steps,
    /// exact entry to 0.1 %. The model range is -1..+1, i.e. percent / 100.
    /// </summary>
    private AdjustmentSliderRow CreateToneRow(string headerKey, StackPanel container) =>
        AddRow(new AdjustmentSliderRow(Loc.Get(headerKey), -100, 100, 0.5, 5, 1, 0.1, 0), container, headerKey);

    /// <summary>
    /// Applies the active language to every static text in the window (the
    /// XAML ships French as the initial fallback) and to the slider-row
    /// headers. Dynamic status messages are localized at the point where
    /// they are set. Called once at startup and on every language change.
    /// </summary>
    private void ApplyLocalizedTexts()
    {
        TitleSubtitle.Text = Loc.Get("AppSubtitle");
        BasicNavItem.Content = Loc.Get("NavBasic");
        AdvancedNavItem.Content = Loc.Get("NavAdvanced");
        OptionsNavItem.Content = Loc.Get("NavOptions");

        DisplayLabel.Text = Loc.Get("DisplayLabel");
        DisplayCombo.PlaceholderText = Loc.Get("DisplayPlaceholder");
        IdentifyBtn.Content = Loc.Get("Identify");
        ProfileLabel.Text = Loc.Get("ProfileLabel");
        ProfileCombo.PlaceholderText = Loc.Get("ProfilePlaceholder");

        PreviewTitle.Text = Loc.Get("PreviewTitle");
        BeforeLabel.Text = Loc.Get("Before");
        AfterLabel.Text = Loc.Get("After");

        LightHeader.Text = Loc.Get("SectionLight");
        ColorHeader.Text = Loc.Get("SectionColor");
        LevelHeader.Text = Loc.Get("SectionLevels");
        GainHeader.Text = Loc.Get("SectionGains");
        FilterHeader.Text = Loc.Get("SectionFilter");

        ResetBtn.Content = Loc.Get("Reset");
        CancelBtn.Content = Loc.Get("Neutral");
        SaveBtn.Content = Loc.Get("Save");

        LanguageTitle.Text = Loc.Get("LanguageTitle");
        LanguageDesc.Text = Loc.Get("LanguageDesc");
        FrenchRadio.Content = Loc.Get("French");
        EnglishRadio.Content = Loc.Get("English");

        DeleteTitle.Text = Loc.Get("DeleteTitle");
        DeleteDesc.Text = Loc.Get("DeleteDesc");
        DeleteCombo.PlaceholderText = Loc.Get("DeletePlaceholder");
        DeleteProfileBtn.Content = Loc.Get("Delete");

        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Header = Loc.Get(_rowHeaderKeys[i]);
        }

        if (_selectedDisplay is not null)
        {
            UpdateActivateButton(GetActiveIcc(_selectedDisplay));
        }
        else
        {
            ActivateProfileBtn.Content = Loc.Get("Activate");
            ToolTipService.SetToolTip(ActivateProfileBtn, Loc.Get("TooltipAssociate"));
        }

        RefreshDeleteCombo();
        SyncLanguageRadios();
    }

    /// <summary>
    /// Rebuilds the Options deletion dropdown from every TeinteLab profile
    /// stored for every display, keeping the current selection when the
    /// profile still exists.
    /// </summary>
    private void RefreshDeleteCombo()
    {
        var selected = DeleteCombo.SelectedItem as DeleteProfileOption;
        DeleteCombo.Items.Clear();
        foreach (var entry in _profileStore.ListAll())
        {
            DeleteCombo.Items.Add(new DeleteProfileOption(entry));
        }

        if (selected is not null)
        {
            DeleteCombo.SelectedItem = DeleteCombo.Items
                .OfType<DeleteProfileOption>()
                .FirstOrDefault(option =>
                    string.Equals(option.Entry.FolderKey, selected.Entry.FolderKey, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(option.Entry.Profile.Key, selected.Entry.Profile.Key, StringComparison.OrdinalIgnoreCase));
        }

        DeleteProfileBtn.IsEnabled = DeleteCombo.SelectedItem is DeleteProfileOption;
    }

    private void DeleteCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        DeleteProfileBtn.IsEnabled = DeleteCombo.SelectedItem is DeleteProfileOption;

    /// <summary>
    /// Deletes the selected TeinteLab profile (entry and ICC file) after two
    /// successive confirmations: the first names what will be erased, the
    /// second states that the deletion is irreversible.
    /// </summary>
    private async void DeleteProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        if (DeleteCombo.SelectedItem is not DeleteProfileOption option)
        {
            return;
        }

        var entry = option.Entry;
        var profile = entry.Profile;

        var firstContent = new StackPanel { Spacing = 6 };
        firstContent.Children.Add(new TextBlock
        {
            Text = Loc.Get("DeleteConfirmContent", profile.Name, profile.IccFileName),
            TextWrapping = TextWrapping.Wrap,
        });

        if (_displays.Any(display => IsSameProfileFile(GetActiveIcc(display), profile.IccFileName)))
        {
            firstContent.Children.Add(new TextBlock
            {
                Text = Loc.Get("DeleteActiveWarning"),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
            });
        }

        var first = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = Loc.Get("DeleteConfirmTitle"),
            Content = firstContent,
            PrimaryButtonText = Loc.Get("Delete"),
            CloseButtonText = Loc.Get("DialogCancel"),
            DefaultButton = ContentDialogButton.Close,
        };

        try
        {
            if (await first.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
        }
        catch (Exception)
        {
            // WinUI allows only one ContentDialog at a time.
            StatusText.Text = Loc.Get("StatusDialogAlreadyOpen");
            return;
        }

        var second = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = Loc.Get("DeleteFinalTitle"),
            Content = new TextBlock
            {
                Text = Loc.Get("DeleteFinalContent", profile.Name),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = Loc.Get("DeleteFinal"),
            CloseButtonText = Loc.Get("DialogCancel"),
            DefaultButton = ContentDialogButton.Close,
        };

        try
        {
            if (await second.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
        }
        catch (Exception)
        {
            StatusText.Text = Loc.Get("StatusDialogAlreadyOpen");
            return;
        }

        try
        {
            // Remove the Windows-side association and installed copy first:
            // deleting only the local JSON/ICC used to leave the profile in
            // the system colour directory and in the display's association
            // list forever. Best effort: local deletion below proceeds even
            // when the Windows side cannot be cleaned (e.g. no admin rights).
            if (IsTeinteLabProfile(profile.IccFileName))
            {
                try
                {
                    var display = _displays.FirstOrDefault(candidate =>
                        string.Equals(
                            DisplayProfileKey.ForDisplay(candidate),
                            entry.FolderKey,
                            StringComparison.OrdinalIgnoreCase));

                    if (display is not null)
                    {
                        _safetyService.RemoveProfile(
                            display,
                            profile.IccFileName,
                            _profileService.GetUserScope(display.Id));
                    }

                    _profileService.UninstallProfile(profile.IccFileName, deleteFile: true);
                }
                catch (Win32Exception)
                {
                    // Uninstalling from the system colour directory needs
                    // admin rights; the local files are still deleted.
                }
                catch (InvalidOperationException)
                {
                    // Not associated (or already uninstalled).
                }
            }

            _profileStore.Delete(entry.FolderKey, profile.Key);

            // Only ever delete files TeinteLab wrote: never a foreign ICC
            // such as sRGB.icm that a seeded profile might have pointed at.
            if (IsTeinteLabProfile(profile.IccFileName))
            {
                var iccPath = Path.Combine(_profileStore.ProfileDirectory, profile.IccFileName);
                if (File.Exists(iccPath))
                {
                    File.Delete(iccPath);
                }
            }

            RefreshDeleteCombo();

            if (_selectedDisplay is not null
                && string.Equals(
                    DisplayProfileKey.ForDisplay(_selectedDisplay),
                    entry.FolderKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                RefreshProfiles(GetActiveIcc(_selectedDisplay));
            }

            StatusText.Text = Loc.Get("StatusProfileDeleted", profile.Name);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Get("StatusDeleteFailed", ex.Message);
        }
    }

    private void SyncLanguageRadios()
    {
        _updatingLanguageRadios = true;
        try
        {
            FrenchRadio.IsChecked = Loc.Current == AppLanguage.French;
            EnglishRadio.IsChecked = Loc.Current == AppLanguage.English;
        }
        finally
        {
            _updatingLanguageRadios = false;
        }
    }

    private void LanguageRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_updatingLanguageRadios)
        {
            return;
        }

        var language = ReferenceEquals(sender, EnglishRadio) ? AppLanguage.English : AppLanguage.French;
        if (language == Loc.Current)
        {
            return;
        }

        // Loc.SetLanguage persists the choice; ApplyLocalizedTexts re-renders
        // the chrome, and RefreshProfiles rebuilds the profile selector so
        // the "(actif)" suffix follows the new language.
        Loc.SetLanguage(language);
        ApplyLocalizedTexts();
        RefreshDisplayCombo();
        if (_selectedDisplay is not null)
        {
            RefreshProfiles(GetActiveIcc(_selectedDisplay));
        }
    }

    /// <summary>
    /// Rebuilds the display selector so "Écran N" follows the new language.
    /// The re-selection is a no-op thanks to the same-display guard in
    /// <see cref="DisplayCombo_SelectionChanged"/>.
    /// </summary>
    private void RefreshDisplayCombo()
    {
        if (_displays.Count == 0)
        {
            return;
        }

        var selected = _selectedDisplay;
        DisplayCombo.Items.Clear();
        for (var i = 0; i < _displays.Count; i++)
        {
            DisplayCombo.Items.Add(new DisplayOption(i + 1, _displays[i]));
        }

        if (selected is not null)
        {
            DisplayCombo.SelectedItem = DisplayCombo.Items
                .OfType<DisplayOption>()
                .FirstOrDefault(option => ReferenceEquals(option.Display, selected));
        }
    }

    private void OnActivated(object? sender, WindowActivatedEventArgs e)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        // WinUI 3 windows are sized through the AppWindow, not Width/Height.
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1100, 720));

        // Mica backdrop for the Windows 11 look. Falls back silently on
        // older builds where it is unavailable.
        try
        {
            SystemBackdrop = new MicaBackdrop();
        }
        catch
        {
            // Keep the default backdrop.
        }

        _ = EnumerateDisplaysAsync();

        // Grow the window once the rows have been measured so neither tab needs
        // a scroll bar to be fully visible.
        DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            FitWindowToContent);
    }

    /// <summary>
    /// Resizes the window (height only) so the tallest tab fits without a
    /// vertical scroll bar. The required height is measured from the live
    /// layout, which keeps it correct on any DPI scale and font size. The size
    /// stays capped to the screen work area.
    /// </summary>
    private void FitWindowToContent()
    {
        if (Content is not FrameworkElement root || root.XamlRoot is null)
        {
            return;
        }

        root.UpdateLayout();

        var viewport = BasicScroll.ViewportHeight;
        var basicExtent = BasicScroll.ExtentHeight;
        if (viewport <= 0.0 || basicExtent <= 0.0)
        {
            return;
        }

        // The advanced tab is collapsed at startup, so it has nothing measured:
        // show it just long enough to read its extent, then restore the tab.
        var advancedExtent = 0.0;
        var basicVisibility = BasicScroll.Visibility;
        var advancedVisibility = AdvancedScroll.Visibility;
        try
        {
            BasicScroll.Visibility = Visibility.Collapsed;
            AdvancedScroll.Visibility = Visibility.Visible;
            root.UpdateLayout();

            // The scroll bar itself is not needed while measuring.
            advancedExtent = AdvancedScroll.ExtentHeight;
        }
        finally
        {
            BasicScroll.Visibility = basicVisibility;
            AdvancedScroll.Visibility = advancedVisibility;
            root.UpdateLayout();
        }

        // Everything that is not the scrolling area: header, status bar, margins.
        var chrome = root.ActualHeight - viewport;
        var needed = chrome + Math.Max(basicExtent, advancedExtent) + 1.0;
        var missing = needed - root.ActualHeight;
        if (missing <= 0.5)
        {
            return;
        }

        var scale = root.XamlRoot.RasterizationScale;
        var target = AppWindow.Size.Height + (int)Math.Ceiling(missing * scale);

        var workArea = Microsoft.UI.Windowing.DisplayArea
            .GetFromWindowId(AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary)
            .WorkArea;
        target = Math.Min(target, workArea.Height - 8);

        if (target > AppWindow.Size.Height)
        {
            // Growing downwards must not push the title bar out of reach.
            var position = AppWindow.Position;
            var maxY = workArea.Y + workArea.Height - target;
            if (position.Y > maxY)
            {
                AppWindow.Move(new global::Windows.Graphics.PointInt32(
                    position.X,
                    Math.Max(workArea.Y, maxY)));
            }

            AppWindow.Resize(new global::Windows.Graphics.SizeInt32(AppWindow.Size.Width, target));
        }
    }

    private async Task EnumerateDisplaysAsync()
    {
        try
        {
            var displays = await Task.Run(() => _displayService.EnumerateDisplays());

            _displays.Clear();
            _displays.AddRange(displays);

            DisplayCombo.Items.Clear();
            for (var i = 0; i < _displays.Count; i++)
            {
                DisplayCombo.Items.Add(new DisplayOption(i + 1, _displays[i]));
            }

            if (_displays.Count > 0)
            {
                // Setting SelectedIndex raises DisplayCombo_SelectionChanged, which
                // assigns _selectedDisplay and loads the saved adjustments.
                DisplayCombo.SelectedIndex = 0;
                IdentifyBtn.IsEnabled = true;
                SaveBtn.IsEnabled = true;
            }
            else
            {
                StatusText.Text = Loc.Get("StatusNoDisplay");
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Get("StatusError", ex.Message);
        }
    }

    private void UpdateStatus(DisplayInfo display, string? activeIccFileName = null)
    {
        var parts = new List<string>
        {
            display.AdvancedColorEnabled ? "HDR" : "SDR",
        };

        var scope = _profileService.GetUserScope(display.Id);
        var mhc2 = _profileService.GetMhc2Capability(display.Id, scope);
        parts.Add(mhc2.IsSupported ? "MHC2" : Loc.Get("StatusNoMhc2"));

        if (!string.IsNullOrWhiteSpace(activeIccFileName))
        {
            parts.Add(Path.GetFileName(activeIccFileName));
        }

        StatusText.Text = string.Join(" · ", parts);
    }

    private void DisplayCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DisplayCombo.SelectedItem is not DisplayOption option)
        {
            return;
        }

        var display = option.Display;

        // Re-selecting the already active display (for example when the combo
        // is rebuilt for a language change) must not reload the profile and
        // discard unsaved slider changes.
        if (ReferenceEquals(_selectedDisplay, display))
        {
            return;
        }

        // The gamma ramp is per-monitor session state: leave the previous display
        // neutral when the user switches screens.
        if (_selectedDisplay is not null && !ReferenceEquals(_selectedDisplay, display))
        {
            CancelPendingLiveUpdate();
            ResetLiveAdjustments(_selectedDisplay.GdiDeviceName);
        }

        _selectedDisplay = display;

        // Gamma-ramp support is a per-display capability (the capture card, for
        // example, refuses ramps). Do not let a refusal on one display disable
        // the live preview after switching to a display that supports it.
        _livePreviewBroken = false;

        LoadDisplayProfile(display);
    }

    /// <summary>
    /// Loads the profiles known for a display, restores the one Windows
    /// currently associates with it (or the default one) and shows them in the
    /// selector.
    /// </summary>
    private void LoadDisplayProfile(DisplayInfo display)
    {
        try
        {
            var activeIcc = GetActiveIcc(display);

            _profiles = _profileStore.List(display, activeIcc).ToList();
            _currentProfileKey = ResolveProfileKey(activeIcc);

            var profile = CurrentProfile;
            var isActive = profile is not null && IsSameProfileFile(profile.IccFileName, activeIcc);

            // When the selected profile's ICC file is already associated with
            // the display, Windows applies its matrix/LUT directly: start the
            // editor at neutral so reopening the app does not double-apply the
            // same adjustments via the live gamma ramp.
            _settings = isActive
                ? AdjustmentSettings.Neutral
                : profile?.Settings ?? AdjustmentSettings.Neutral;
            _originalSettings = _settings;
            SyncSlidersToSettings();
            UpdatePreview();
            UpdateProfileCombo(activeIcc);
            UpdateStatus(display, activeIcc);

            // Loading a display only displays the profile's parameters: the
            // live gamma ramp stays at identity (the active ICC, if any,
            // already carries the look). Pushing the ramp here would apply
            // a profile that was only selected, not activated.
            CancelPendingLiveUpdate();
            ResetLiveAdjustments(display.GdiDeviceName);
        }
        catch (Exception ex)
        {
            _settings = AdjustmentSettings.Neutral;
            _originalSettings = AdjustmentSettings.Neutral;
            SyncSlidersToSettings();
            UpdatePreview();
            ProfileCombo.IsEnabled = false;
            ActivateProfileBtn.IsEnabled = false;
            StatusText.Text = Loc.Get("StatusProfileError", ex.Message);
        }
    }

    /// <summary>The profile currently being edited.</summary>
    private SavedProfile? CurrentProfile =>
        _profiles.FirstOrDefault(profile => profile.Key == _currentProfileKey);

    /// <summary>Profile associated with the display by Windows, if any.</summary>
    private string? GetActiveIcc(DisplayInfo display)
    {
        try
        {
            return _profileService.GetDefaultProfile(
                display.Id,
                _profileService.GetUserScope(display.Id));
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Picks the profile to show: the one Windows has associated with the
    /// display, otherwise the default one.
    /// </summary>
    private string ResolveProfileKey(string? activeIcc)
    {
        var match = _profiles.FirstOrDefault(
            profile => IsSameProfileFile(profile.IccFileName, activeIcc));

        var fallback = _profiles.FirstOrDefault(
                           profile => string.Equals(profile.Key, "default", StringComparison.Ordinal))
                       ?? _profiles.FirstOrDefault();

        return (match ?? fallback)?.Key ?? "default";
    }

    private static bool IsSameProfileFile(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left)
        && !string.IsNullOrWhiteSpace(right)
        && string.Equals(Path.GetFileName(left), Path.GetFileName(right), StringComparison.OrdinalIgnoreCase);

    private void UpdateProfileCombo(string? activeIcc)
    {
        _suppressProfileEvents = true;
        try
        {
            ProfileCombo.Items.Clear();

            ProfileOption? selected = null;
            foreach (var profile in _profiles)
            {
                var option = new ProfileOption(
                    profile,
                    IsSameProfileFile(profile.IccFileName, activeIcc));

                ProfileCombo.Items.Add(option);
                if (string.Equals(profile.Key, _currentProfileKey, StringComparison.Ordinal))
                {
                    selected = option;
                }
            }

            ProfileCombo.SelectedItem = selected ?? ProfileCombo.Items.FirstOrDefault();
            ProfileCombo.IsEnabled = _profiles.Count > 0;
        }
        finally
        {
            _suppressProfileEvents = false;
        }

        _currentProfileIsActive = CurrentProfile is not null
                                  && IsSameProfileFile(CurrentProfile.IccFileName, activeIcc);
        _inactivePreviewHintShown = false;

        UpdateActivateButton(activeIcc);
    }

    /// <summary>
    /// The activation button is useful for any selected profile that is not
    /// the one already associated with the display: when its ICC file does
    /// not exist yet (the seeded default on a fresh install), activating
    /// builds the file from the current settings instead of dead-ending.
    /// </summary>
    private void UpdateActivateButton(string? activeIcc)
    {
        var profile = CurrentProfile;
        var isActive = profile is not null
                       && IsSameProfileFile(profile.IccFileName, activeIcc);
        var exists = profile is not null
                     && !string.IsNullOrWhiteSpace(profile.IccFileName)
                     && File.Exists(Path.Combine(_profileStore.ProfileDirectory, profile.IccFileName));

        ActivateProfileBtn.Content = isActive
            ? Loc.Get("ActiveProfile")
            : exists ? Loc.Get("Activate") : Loc.Get("CreateAndActivate");
        ActivateProfileBtn.IsEnabled = profile is not null && !isActive;

        ToolTipService.SetToolTip(
            ActivateProfileBtn,
            isActive
                ? Loc.Get("TooltipAlreadyActive")
                : exists
                    ? Loc.Get("TooltipAssociate")
                    : Loc.Get("TooltipCreateAndActivate"));
    }

    /// <summary>
    /// Switches the profile being edited. The adjustments follow immediately;
    /// associating the profile with the display is an explicit action (the
    /// activation button) so browsing profiles cannot trigger an elevation
    /// prompt.
    /// </summary>
    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProfileEvents
            || _selectedDisplay is null
            || ProfileCombo.SelectedItem is not ProfileOption option)
        {
            return;
        }

        if (string.Equals(option.Profile.Key, _currentProfileKey, StringComparison.Ordinal))
        {
            return;
        }

        var loaded = _profileStore.Load(_selectedDisplay, option.Profile.Key) ?? option.Profile;
        _currentProfileKey = loaded.Key;

        var activeIcc = GetActiveIcc(_selectedDisplay);
        var isActive = IsSameProfileFile(loaded.IccFileName, activeIcc);
        _currentProfileIsActive = isActive;
        _inactivePreviewHintShown = false;
        if (isActive)
        {
            // Windows already applies the active ICC profile: keep the editor
            // at zero so the gamma ramp does not apply it a second time.
            ResetEditorToNeutral(_selectedDisplay.GdiDeviceName);
        }
        else
        {
            _settings = loaded.Settings;
            _originalSettings = _settings;
            SyncSlidersToSettings();
            UpdatePreview();
            // Display only: sliders and in-app preview show the profile,
            // but the live gamma ramp stays untouched until the profile
            // is activated.
            CancelPendingLiveUpdate();
            ResetLiveAdjustments(_selectedDisplay.GdiDeviceName);
        }

        UpdateActivateButton(activeIcc);
        StatusText.Text = isActive
            ? Loc.Get("StatusProfileSelectedActive", loaded.Name)
            : Loc.Get("StatusProfileLoaded", loaded.Name);
    }

    /// <summary>
    /// Associates the selected profile with the display so every application
    /// (and Windows itself in advanced colour mode) uses it. When the
    /// profile has no ICC file yet, the current settings are first written
    /// as its ICC file (see the missing-file branch below).
    /// </summary>
    private async void ActivateProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedDisplay is null || CurrentProfile is not { } profile)
        {
            return;
        }

        var path = Path.Combine(_profileStore.ProfileDirectory, profile.IccFileName);
        if (!File.Exists(path))
        {
            // No ICC file yet (the seeded default profile on a fresh
            // install): build it from the current editor settings and
            // associate it, exactly as saving the selected profile does.
            // Without this the only profile in the list could never be
            // activated, so live preview would stay off forever.
            await SaveProfileToDisplayAsync(_settings.Clamped(), replaceSelected: true, customName: string.Empty);
            return;
        }

        try
        {
            ActivateProfileBtn.IsEnabled = false;
            var scope = _profileService.GetUserScope(_selectedDisplay.Id);

            if (scope == ProfileScope.SystemWide && !IsElevated())
            {
                if (!await ApplyProfileElevatedAsync(path))
                {
                    return;
                }
            }
            else
            {
                _profileService.InstallProfile(path);
                _safetyService.ApplyProfile(_selectedDisplay, profile.IccFileName, scope);
            }

            // The newly activated ICC profile now carries the look; clear the
            // sliders and live gamma ramp so nothing is applied twice.
            _livePreviewBroken = false;
            ResetEditorToNeutral(_selectedDisplay.GdiDeviceName);

            var activeIcc = GetActiveIcc(_selectedDisplay);
            UpdateProfileCombo(activeIcc);
            UpdateStatus(_selectedDisplay, activeIcc);
            StatusText.Text = Loc.Get("StatusActivated", profile.Name, _selectedDisplay.FriendlyName);
        }
        catch (Win32Exception)
        {
            StatusText.Text = Loc.Get("StatusAdminRequired");
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Get("StatusActivateFailed", ex.Message);
        }
        finally
        {
            UpdateActivateButton(GetActiveIcc(_selectedDisplay));
        }
    }

    /// <summary>Re-reads the profiles of the selected display from disk.</summary>
    private void RefreshProfiles(string? activeIcc)
    {
        if (_selectedDisplay is null)
        {
            return;
        }

        _profiles = _profileStore.List(_selectedDisplay, activeIcc).ToList();
        if (!_profiles.Any(profile => string.Equals(profile.Key, _currentProfileKey, StringComparison.Ordinal)))
        {
            _currentProfileKey = ResolveProfileKey(activeIcc);
        }

        UpdateProfileCombo(activeIcc);
        UpdateStatus(_selectedDisplay, activeIcc);
    }

    private void SyncSlidersToSettings()
    {
        // Tone/saturation rows display percent; the model stores fractions.
        _brightnessRow.SetValue(_settings.Brightness * 100.0);
        _contrastRow.SetValue(_settings.Contrast * 100.0);
        _shadowsRow.SetValue(_settings.Shadows * 100.0);
        _highlightsRow.SetValue(_settings.Highlights * 100.0);
        _temperatureRow.SetValue(_settings.TemperatureKelvin);
        _tintRow.SetValue(_settings.Tint);
        _saturationRow.SetValue(_settings.Saturation * 100.0);
        _blackLevelRow.SetValue(_settings.BlackLevel * 100.0);
        _whiteLevelRow.SetValue(_settings.WhiteLevel * 100.0);
        _gammaRow.SetValue(_settings.Gamma);
        _gainRRow.SetValue(_settings.GainR);
        _gainGRow.SetValue(_settings.GainG);
        _gainBRow.SetValue(_settings.GainB);
        _vibranceRow.SetValue(_settings.Vibrance);
        _sharpnessRow.SetValue(_settings.Sharpness);

        CancelBtn.IsEnabled = !_settings.IsFullyNeutral;
    }

    private void UpdateSettingsFromRows()
    {
        _settings = _settings with
        {
            Brightness = _brightnessRow.Value / 100.0,
            Contrast = _contrastRow.Value / 100.0,
            Shadows = _shadowsRow.Value / 100.0,
            Highlights = _highlightsRow.Value / 100.0,
            TemperatureKelvin = _temperatureRow.Value,
            Tint = _tintRow.Value,
            Saturation = _saturationRow.Value / 100.0,
            BlackLevel = _blackLevelRow.Value / 100.0,
            WhiteLevel = _whiteLevelRow.Value / 100.0,
            Gamma = _gammaRow.Value,
            GainR = _gainRRow.Value,
            GainG = _gainGRow.Value,
            GainB = _gainBRow.Value,
            Vibrance = _vibranceRow.Value,
            Sharpness = _sharpnessRow.Value,
        };

        CancelBtn.IsEnabled = !_settings.IsFullyNeutral;
    }

    private void Row_ValueChanged(object? sender, EventArgs e)
    {
        UpdateSettingsFromRows();
        UpdatePreview();
        ScheduleLiveUpdate();
    }

    private void UpdatePreview()
    {
        UpdateSwatchPreview();

        if (CurveCanvas is null)
        {
            return;
        }

        const double width = 380;
        const double height = 110;

        var lut = CurveBuilder.BuildLut(_settings);

        CurveCanvas.Children.Clear();

        // Dashed identity reference (y = x).
        var reference = new Line
        {
            X1 = 0,
            Y1 = height,
            X2 = width,
            Y2 = 0,
            Stroke = GetReferenceBrush(),
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 4 },
        };
        CurveCanvas.Children.Add(reference);

        // Tone curve, downsampled to one point per pixel column.
        var points = new PointCollection();
        var lastIndex = lut.Length - 1;
        for (var i = 0; i <= width; i++)
        {
            var index = (int)((long)i * lastIndex / width);
            points.Add(new global::Windows.Foundation.Point(i, height - lut[index] * height));
        }

        var curve = new Polyline
        {
            Stroke = GetCurveBrush(),
            StrokeThickness = 2,
            Points = points,
        };
        CurveCanvas.Children.Add(curve);
    }

    // ----- In-app real-time color preview -----

    /// <summary>Sample palette shown in the Before/After swatches and the bars row.</summary>
    private static readonly (byte R, byte G, byte B)[] PreviewPalette =
    [
        (255, 0, 0),      // Rouge
        (255, 165, 0),    // Orange
        (255, 255, 0),    // Jaune
        (0, 128, 0),      // Vert
        (0, 255, 255),    // Cyan
        (0, 0, 255),      // Bleu
        (128, 0, 128),    // Violet
        (255, 0, 255),    // Magenta
        (255, 255, 255),  // Blanc
        (128, 128, 128),  // Gris
        (0, 0, 0),        // Noir
    ];

    private bool _previewLayoutInitialized;

    /// <summary>Columns used to lay out the swatch grids (WrapPanel does not exist in WinUI 3).</summary>
    private const int SwatchColumns = 4;

    /// <summary>
    /// Rebuilds the Before/After swatches and the bars row with the same math as
    /// the committed ICC path, so every slider move gives visible feedback inside
    /// the app even when the display driver refuses gamma ramps.
    /// </summary>
    private void UpdateSwatchPreview()
    {
        if (BeforeSwatches is null || AfterSwatches is null || ColorBarsGrid is null)
        {
            return;
        }

        var transform = new ProfileColorTransform(_settings);

        EnsurePreviewLayout();

        BeforeSwatches.Children.Clear();
        AfterSwatches.Children.Clear();
        ColorBarsGrid.Children.Clear();

        for (var i = 0; i < PreviewPalette.Length; i++)
        {
            var (r, g, b) = PreviewPalette[i];

            var before = CreateSwatch(r, g, b);
            PlaceInGrid(before, i);
            BeforeSwatches.Children.Add(before);

            var (ar, ag, ab) = transform.Apply(r, g, b);

            var after = CreateSwatch(ar, ag, ab);
            PlaceInGrid(after, i);
            AfterSwatches.Children.Add(after);

            var bar = CreateBar(ar, ag, ab);
            Grid.SetColumn(bar, i);
            ColorBarsGrid.Children.Add(bar);
        }
    }

    private void EnsurePreviewLayout()
    {
        if (_previewLayoutInitialized)
        {
            return;
        }

        _previewLayoutInitialized = true;
        for (var i = 0; i < PreviewPalette.Length; i++)
        {
            ColorBarsGrid.ColumnDefinitions.Add(new ColumnDefinition());
        }

        AddSwatchLayout(BeforeSwatches);
        AddSwatchLayout(AfterSwatches);
    }

    private static void AddSwatchLayout(Grid grid)
    {
        var rows = (PreviewPalette.Length + SwatchColumns - 1) / SwatchColumns;
        for (var i = 0; i < SwatchColumns; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition());
        }

        for (var i = 0; i < rows; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
        }
    }

    private static void PlaceInGrid(FrameworkElement element, int index)
    {
        Grid.SetRow(element, index / SwatchColumns);
        Grid.SetColumn(element, index % SwatchColumns);
    }

    private static Border CreateSwatch(byte r, byte g, byte b) => new()
    {
        Width = 28,
        Height = 28,
        CornerRadius = new global::Microsoft.UI.Xaml.CornerRadius(4),
        Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, r, g, b)),
        Margin = new global::Microsoft.UI.Xaml.Thickness(3),
    };

    private static Border CreateBar(byte r, byte g, byte b) => new()
    {
        Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, r, g, b)),
    };

    private Brush GetCurveBrush()
    {
        if (_curveBrush is null)
        {
            _curveBrush = CreateThemeBrush("SystemAccentColor")
                ?? new SolidColorBrush(global::Microsoft.UI.Colors.DodgerBlue);
        }

        return _curveBrush;
    }

    private Brush? _referenceBrush;

    private Brush GetReferenceBrush()
    {
        _referenceBrush ??= new SolidColorBrush(global::Microsoft.UI.Colors.Gray) { Opacity = 0.6 };
        return _referenceBrush;
    }

    private static Brush? CreateThemeBrush(string key)
    {
        if (Application.Current?.Resources is ResourceDictionary resources
            && resources.TryGetValue(key, out var value))
        {
            return value switch
            {
                Brush brush => brush,
                global::Windows.UI.Color color => new SolidColorBrush(color),
                _ => null,
            };
        }

        return null;
    }

    private void IdentifyBtn_Click(object sender, RoutedEventArgs e)
    {
        if (DisplayCombo.SelectedItem is not DisplayOption option || _selectedDisplay is null)
        {
            return;
        }

        try
        {
            var bounds = _displayService.GetMonitorBounds(_selectedDisplay.GdiDeviceName);
            _ = new IdentifyOverlayWindow(option.Number, _selectedDisplay, bounds);
            StatusText.Text = Loc.Get("StatusIdentifying", _selectedDisplay.FriendlyName);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Get("StatusIdentifyFailed", ex.Message);
        }
    }

    private void ResetBtn_Click(object sender, RoutedEventArgs e)
    {
        // Restore the reference snapshot taken when the display profile was
        // loaded (or last saved): this undoes every unsaved slider change
        // instead of forcing the neutral look, which is what "Neutre" is for.
        CancelPendingLiveUpdate();
        _livePreviewBroken = false;
        _settings = _originalSettings;
        SyncSlidersToSettings();
        UpdatePreview();
        ApplyLiveAdjustments();
        StatusText.Text = Loc.Get("StatusRestored");
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        // All-zero look.
        CancelPendingLiveUpdate();
        _livePreviewBroken = false;
        _settings = AdjustmentSettings.Neutral;
        SyncSlidersToSettings();
        UpdatePreview();
        ApplyLiveAdjustments();
        StatusText.Text = Loc.Get("StatusZeroed");
    }

    private void RootNav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        // Toggle the ScrollViewers themselves: leaving a hidden tab's
        // ScrollViewer visible would make it swallow pointer input meant for
        // the controls underneath (all live in the same grid cell). Exactly
        // one pane must be visible: "options" previously fell through to the
        // Basic pane because only "advanced" was tested.
        var tag = item.Tag as string;
        BasicScroll.Visibility = string.Equals(tag, "basic", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        AdvancedScroll.Visibility = string.Equals(tag, "advanced", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        OptionsScroll.Visibility = string.Equals(tag, "options", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;

        // The preview (before/after, colour bars, gamma curve) belongs to the
        // adjustment tabs only: hide it on Options and give the column to the
        // settings pane instead of leaving an empty 420 px gutter.
        var isOptions = string.Equals(tag, "options", StringComparison.OrdinalIgnoreCase);
        PreviewPanel.Visibility = isOptions ? Visibility.Collapsed : Visibility.Visible;
        PreviewColumn.Width = isOptions ? GridLength.Auto : new GridLength(420);
    }

    private async void SaveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedDisplay == null)
        {
            return;
        }

        var clamped = _settings.Clamped();
        var selectedProfile = CurrentProfile;
        var selectedName = selectedProfile?.Name ?? $"TeinteLab – {_selectedDisplay.FriendlyName}";

        // Default mode updates the profile currently selected in the combo; the
        // second mode writes a new profile under a name the user types. Both
        // install the ICC file and associate it with the display.
        var modeCombo = new ComboBox
        {
            ItemsSource = new[]
            {
                Loc.Get("DialogUpdate", selectedName),
                Loc.Get("DialogNewName"),
            },
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var nameBox = new TextBox
        {
            Text = selectedName,
            PlaceholderText = Loc.Get("DialogProfileNamePlaceholder"),
            IsEnabled = false,
            Margin = new Thickness(0, 8, 0, 0),
        };

        modeCombo.SelectionChanged += (_, _) =>
        {
            var copying = modeCombo.SelectedIndex == 1;
            nameBox.IsEnabled = copying;

            // Saving under a new name must not silently overwrite the profile
            // being edited: start from a copy-suffixed name.
            if (copying && string.Equals(nameBox.Text.Trim(), selectedName, StringComparison.Ordinal))
            {
                nameBox.Text = selectedName + " 2";
            }

            if (copying)
            {
                nameBox.SelectAll();
            }
        };

        var activeProfile = GetActiveIcc(_selectedDisplay);

        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(new TextBlock
        {
            Text = Loc.Get("DialogDisplay", _selectedDisplay.FriendlyName),
        });
        content.Children.Add(new TextBlock
        {
            Text = Loc.Get("DialogEditing", selectedName) +
                   (selectedProfile is null || string.IsNullOrWhiteSpace(selectedProfile.IccFileName)
                       ? string.Empty
                       : $" ({selectedProfile.IccFileName})"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
        });
        content.Children.Add(new TextBlock
        {
            Text = Loc.Get("DialogInstalled"),
            TextWrapping = TextWrapping.Wrap,
        });

        if (!string.IsNullOrWhiteSpace(activeProfile))
        {
            content.Children.Add(new TextBlock
            {
                Text = Loc.Get("DialogActiveProfile", Path.GetFileName(activeProfile)),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = Loc.Get("DialogNonNeutral", GetNonNeutralCount(clamped)),
        });
        content.Children.Add(new TextBlock
        {
            Text = Loc.Get("DialogMode"),
            Margin = new Thickness(0, 8, 0, 2),
        });
        content.Children.Add(modeCombo);
        content.Children.Add(nameBox);

        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = Loc.Get("DialogTitle"),
            Content = content,
            PrimaryButtonText = Loc.Get("DialogApply"),
            CloseButtonText = Loc.Get("DialogCancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        var result = ContentDialogResult.None;
        try
        {
            result = await dialog.ShowAsync();
        }
        catch (Exception)
        {
            // WinUI allows only one ContentDialog at a time: a double click on
            // "Enregistrer sous…" would otherwise crash the app.
            StatusText.Text = Loc.Get("StatusDialogAlreadyOpen");
            return;
        }

        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        var replaceSelected = modeCombo.SelectedIndex == 0;
        var customName = nameBox.Text.Trim();

        if (!replaceSelected && string.IsNullOrWhiteSpace(customName))
        {
            StatusText.Text = Loc.Get("StatusSaveCancelledEmpty");
            return;
        }

        await SaveProfileToDisplayAsync(clamped, replaceSelected, customName);
    }

    /// <summary>
    /// Builds an ICC profile with an MHC2 tag from the current adjustments,
    /// validates it, installs it and associates it with the selected display.
    /// In update mode the selected profile keeps its ICC file name and
    /// description; otherwise the custom name becomes both the ICC description
    /// and part of the file name. Either way the profile and its adjustments
    /// are saved so the selector can show them later.
    /// </summary>
    private async Task SaveProfileToDisplayAsync(
        AdjustmentSettings clamped,
        bool replaceSelected,
        string customName)
    {
        if (_selectedDisplay is null)
        {
            return;
        }

        try
        {
            SaveBtn.IsEnabled = false;

            // The MHC2 tag stores the display's luminance range; fall back to a
            // typical SDR white level when the display does not report one.
            var maxNits = _selectedDisplay.SdrWhiteLevelNits > 0
                ? _selectedDisplay.SdrWhiteLevelNits
                : 200.0;

            var mhc2 = Mhc2Tag.FromAdjustments(clamped, maxNits);

            var stableKey = DisplayProfileKey.ForDisplay(_selectedDisplay);
            var selected = CurrentProfile;

            SavedProfile target;
            var overwritingExisting = false;
            if (replaceSelected)
            {
                // Update the profile the user is editing: keeping its ICC file
                // name preserves the WCS association across reboots.
                target = selected is not null
                    ? new SavedProfile
                    {
                        Key = selected.Key,
                        Name = selected.Name,
                        IccFileName = selected.IccFileName,
                    }
                    : new SavedProfile
                    {
                        Key = "default",
                        Name = $"TeinteLab – {_selectedDisplay.FriendlyName}",
                        IccFileName = $"TeinteLab_{stableKey}.icc",
                    };

                if (!IsTeinteLabProfile(target.IccFileName))
                {
                    target.IccFileName = $"TeinteLab_{stableKey}.icc";
                }
            }
            else
            {
                var name = customName.Trim();
                var iccFileName = $"TeinteLab_{stableKey}_{ProfileStore.ToKey(name)}.icc";

                var existing = _profiles.FirstOrDefault(
                    profile => IsSameProfileFile(profile.IccFileName, iccFileName));

                if (existing is not null)
                {
                    // Overwriting an existing profile is allowed only when the
                    // current adjustments differ from its saved ones; identical
                    // settings mean there is nothing new to write.
                    if (AdjustmentSettings.ValuesEqual(existing.Settings, clamped))
                    {
                        StatusText.Text = Loc.Get("StatusNameInUse", name);
                        return;
                    }

                    // Keep the existing key so the saved entry is replaced in
                    // place and the ICC file is rewritten under its own name.
                    overwritingExisting = true;
                    target = new SavedProfile
                    {
                        Key = existing.Key,
                        Name = name,
                        IccFileName = existing.IccFileName,
                    };
                }
                else
                {
                    target = new SavedProfile
                    {
                        Key = string.Empty,
                        Name = name,
                        IccFileName = iccFileName,
                    };
                }
            }

            var description = target.Name;
            var profileName = target.IccFileName;

            var spec = new DisplayProfileSpec
            {
                Description = description,
                Mhc2 = mhc2,
                CreationTime = DateTimeOffset.Now,
            };

            // The WCS association APIs expect the profile's file name, including
            // its extension; omitting it fails with ERROR_FILE_NOT_FOUND.
            var path = Path.Combine(_profileStore.ProfileDirectory, profileName);

            Directory.CreateDirectory(_profileStore.ProfileDirectory);
            File.WriteAllBytes(path, IccProfileBuilder.Build(spec));

            var validation = ColorProfileValidator.ValidateFile(path);
            if (!validation.ManagedValid || !validation.WindowsValid)
            {
                var detail = validation.ManagedErrors.Count > 0
                    ? validation.ManagedErrors[0]
                    : $"HRESULT 0x{validation.WindowsError:X8}";
                StatusText.Text = Loc.Get("StatusInvalidProfile", detail);
                return;
            }

            var scope = _profileService.GetUserScope(_selectedDisplay.Id);

            // System-wide associations are stored in HKLM and require an
            // elevated process; per-user associations work unelevated.
            if (scope == ProfileScope.SystemWide && !IsElevated())
            {
                if (!await ApplyProfileElevatedAsync(path))
                {
                    return;
                }
            }
            else
            {
                _profileService.InstallProfile(path);
                _safetyService.ApplyProfile(_selectedDisplay, profileName, scope);
            }

            target.Settings = clamped;
            var saved = _profileStore.Save(_selectedDisplay, target);
            _currentProfileKey = saved.Key;

            // The look now lives in the ICC profile: Windows (and every
            // colour-managed application) applies it. Keeping the same values
            // in the sliders would push them a second time as a gamma ramp, so
            // the editor goes back to neutral. The profile keeps its settings
            // on disk; only the live layer is cleared.
            ResetEditorToNeutral(_selectedDisplay.GdiDeviceName);

            RefreshProfiles(GetActiveIcc(_selectedDisplay));

            StatusText.Text = overwritingExisting
                ? Loc.Get("StatusOverwritten", saved.Name, _selectedDisplay.FriendlyName)
                : Loc.Get("StatusSaved", saved.Name, _selectedDisplay.FriendlyName);
        }
        catch (Win32Exception)
        {
            StatusText.Text = Loc.Get("StatusInstallAdmin");
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Get("StatusApplyFailed", ex.Message);
        }
        finally
        {
            SaveBtn.IsEnabled = true;
        }
    }

    /// <summary>True when a profile file name was written by TeinteLab.</summary>
    private static bool IsTeinteLabProfile(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && fileName.StartsWith("TeinteLab_", StringComparison.OrdinalIgnoreCase)
        && fileName.EndsWith(".icc", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Relaunches this executable with "runas" so the profile can be installed
    /// and associated in the system-wide scope. Returns true when the elevated
    /// helper reports success.
    /// </summary>
    private async Task<bool> ApplyProfileElevatedAsync(string profilePath)
    {
        if (_selectedDisplay is null)
        {
            return false;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath)
            || !string.Equals(Path.GetExtension(exePath), ".exe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Path.GetFileName(exePath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text =
                Loc.Get("StatusSystemScope");
            return false;
        }

        var statusFile = Path.Combine(Path.GetTempPath(), "TeinteLab-apply-status.txt");
        try
        {
            File.Delete(statusFile);
        }
        catch (IOException)
        {
            // A stale status file only affects the error message.
        }

        var startInfo = new ProcessStartInfo(exePath)
        {
            UseShellExecute = true,
            Verb = "runas",
        };
        startInfo.ArgumentList.Add("--apply-profile");
        startInfo.ArgumentList.Add(profilePath);
        startInfo.ArgumentList.Add(_selectedDisplay.Id.AdapterLuid.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add(_selectedDisplay.Id.SourceId.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add(statusFile);

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                StatusText.Text = Loc.Get("StatusElevatedLaunchFailed");
                return false;
            }

            await process.WaitForExitAsync();

            if (process.ExitCode == 0)
            {
                return true;
            }

            var detail = ReadStatusFile(statusFile) ?? $"code {process.ExitCode}";
            StatusText.Text = Loc.Get("StatusApplyFailed", detail);
            return false;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            StatusText.Text = Loc.Get("StatusAdminRefused");
            return false;
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Get("StatusApplyFailed", ex.Message);
            return false;
        }
    }

    private static string? ReadStatusFile(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static bool IsElevated()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    private static int GetNonNeutralCount(AdjustmentSettings settings)
    {
        var count = 0;
        if (!settings.IsProfileNeutral)
        {
            count++;
        }

        if (!settings.IsFilterNeutral)
        {
            count++;
        }

        return count;
    }

    // ----- Live gamma-ramp preview -----

    /// <summary>
    /// Requests a live preview update. Slider dragging raises many ValueChanged
    /// events per second; a dispatcher timer coalesces them so the gamma ramp is
    /// pushed to the monitor at a steady rate instead of on every event.
    /// </summary>
    private void ScheduleLiveUpdate()
    {
        // Edits only reach the monitor while editing the profile Windows
        // currently associates with the display. Other profiles are
        // previewed in-app only until activated. Say so once instead of
        // failing silently: on a fresh install no TeinteLab profile is
        // active yet, so every first slider drag looks broken.
        if (!_currentProfileIsActive)
        {
            if (_selectedDisplay is not null
                && !_livePreviewBroken
                && !_settings.IsFullyNeutral
                && !_inactivePreviewHintShown)
            {
                _inactivePreviewHintShown = true;
                StatusText.Text = Loc.Get("StatusLivePreviewInactive");
            }

            return;
        }

        if (_selectedDisplay is null || _livePreviewBroken)
        {
            return;
        }

        _liveUpdatePending = true;

        var timer = _liveUpdateTimer ??= CreateLiveUpdateTimer();
        timer.Start();
    }

    private DispatcherQueueTimer CreateLiveUpdateTimer()
    {
        var timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(60);
        timer.Tick += (_, _) =>
        {
            if (!_liveUpdatePending)
            {
                timer.Stop();
                return;
            }

            _liveUpdatePending = false;
            timer.Stop();
            ApplyLiveAdjustments();
        };

        return timer;
    }

    /// <summary>Pushes the current settings to the selected monitor as a gamma ramp.</summary>
    private void ApplyLiveAdjustments()
    {
        // Direct callers (reset / cancel) also respect the active-profile
        // gate: only the profile associated with the display pushes a
        // live gamma ramp.
        if (!_currentProfileIsActive || _selectedDisplay is null || _livePreviewBroken)
        {
            return;
        }

        try
        {
            var result = GammaRampService.ApplyLive(_selectedDisplay.GdiDeviceName, _settings);
            if (result == GammaRampService.LiveApplyResult.ClampedToDriverLimits)
            {
                StatusText.Text =
                    Loc.Get("StatusPreviewClamped");
            }
        }
        catch (Exception)
        {
            // Report once: the driver may refuse gamma ramps (for example a
            // display in HDR mode). The in-app swatch preview keeps working and
            // saving the ICC profile still feeds colour-managed apps.
            if (!_livePreviewBroken)
            {
                _livePreviewBroken = true;
                StatusText.Text =
                    Loc.Get("StatusGammaRefused");
            }
        }
    }

    private void CancelPendingLiveUpdate()
    {
        _liveUpdatePending = false;
        _liveUpdateTimer?.Stop();
    }

    private void ResetEditorToNeutral(string? gdiDeviceName)
    {
        CancelPendingLiveUpdate();
        _livePreviewBroken = false;
        _settings = AdjustmentSettings.Neutral;
        _originalSettings = AdjustmentSettings.Neutral;
        SyncSlidersToSettings();
        UpdatePreview();
        ResetLiveAdjustments(gdiDeviceName);
    }

    /// <summary>Restores the identity ramp on one monitor (best effort).</summary>
    private static void ResetLiveAdjustments(string? gdiDeviceName)
    {
        if (string.IsNullOrWhiteSpace(gdiDeviceName))
        {
            return;
        }

        try
        {
            GammaRampService.ApplyNeutral(gdiDeviceName);
        }
        catch
        {
            // Nothing useful to do: the ramp is session state and clears on
            // sign-out or driver reset anyway.
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs e)
    {
        if (_selectedDisplay is null)
        {
            return;
        }

        // Windows does not apply ICC profile data to the SDR desktop outside
        // advanced colour mode, so the gamma ramp is what keeps the look on
        // screen. Leave the monitor matching the committed adjustments (the
        // selected profile as it was saved); unsaved slider experiments are
        // discarded. The ramp only ever carries live edits for the profile
        // Windows associates with the display: closing on a non-active profile
        // restores the identity ramp so the active ICC's look shows instead
        // of the selected profile's saved adjustments.
        var committed = _originalSettings;
        if (!_currentProfileIsActive || committed.IsProfileNeutral)
        {
            ResetLiveAdjustments(_selectedDisplay.GdiDeviceName);
            return;
        }

        try
        {
            GammaRampService.Apply(_selectedDisplay.GdiDeviceName, committed);
        }
        catch (Exception)
        {
            ResetLiveAdjustments(_selectedDisplay.GdiDeviceName);
        }
    }
}
