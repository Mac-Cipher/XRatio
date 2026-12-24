using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using XRatio.Core.Configuration;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildOptionsTab()
    {
        ConfigureTextBox(_port, "e.g. 3773");
        ConfigureTextBox(_minimumPeers, "e.g. 5");
        ConfigureTextBox(_downloadRatioMin, "e.g. 0");
        ConfigureTextBox(_downloadRatioMax, "e.g. 0.05");
        ConfigureTextBox(_uploadRatioMin, "e.g. 4");
        ConfigureTextBox(_uploadRatioMax, "e.g. 8");
        ConfigureTextBox(_boost, "e.g. 15");
        ConfigureTextBox(_boostChance, "e.g. 5");
        _onlyTrackers.Content = "Accept tracker traffic only";
        _onlyLocal.Content = "Listen on localhost only (required)";
        _proxyDebugLogging.Content = "Write redacted proxy debug log";
        _noDownload.Content = "Report download as zero";
        _pretendSeed.Content = "Pretend to seed (completed torrents only)";
        ConfigureCheckBox(_onlyTrackers);
        ConfigureCheckBox(_onlyLocal);
        _onlyLocal.IsEnabled = false;
        ConfigureCheckBox(_proxyDebugLogging);
        ConfigureCheckBox(_noDownload);
        ConfigureCheckBox(_pretendSeed);
        // Download reporting is intentionally always enabled. Use Pause or
        // Stop to suspend announce rewriting instead of toggling this mode.
        _noDownload.IsChecked = true;
        _noDownload.IsEnabled = false;
        // Keep the initial surface aligned with the model defaults while the
        // persisted settings load asynchronously on window open.
        _pretendSeed.IsChecked = true;
        ConfigureComboBox(_themeMode, 180);
        _themeMode.ItemsSource = ThemePalette.Options;
        _themeMode.SelectedIndex = 0;
        _themeMode.SelectionChanged += (_, _) =>
        {
            ApplyTheme(SelectedThemeMode(), SelectedAccentColor());
            if (!_suppressLanguageSelection)
                MarkSettingsDirty();
        };
        ConfigureComboBox(_accentColor, 180);
        _accentColor.ItemsSource = AccentPalette.Options;
        _accentColor.SelectedIndex = 0;
        _accentColor.SelectionChanged += (_, _) =>
        {
            ApplyTheme(SelectedThemeMode(), SelectedAccentColor());
            if (!_suppressLanguageSelection)
                MarkSettingsDirty();
        };
        ConfigureComboBox(_trayIconStyle, 180);
        _trayIconStyle.ItemsSource = TrayIconStyles;
        _trayIconStyle.SelectedIndex = 0;
        _trayIconStyle.SelectionChanged += (_, _) =>
        {
            if (!_suppressLanguageSelection)
                MarkSettingsDirty();
        };
        ConfigureComboBox(_languageMode, 180);
        _languageMode.ItemTemplate = new FuncDataTemplate<string>((value, _) => BuildLanguageOption(value));
        _languageMode.ItemsSource = UiText.LanguageLabels;
        _languageMode.SelectedIndex = 0;
        _languageMode.SelectionChanged += (_, _) =>
        {
            if (_suppressLanguageSelection)
                return;
            _language = SelectedLanguage();
            ApplyLocalization();
            UpdateSimulationStopEditor();
            RefreshTorrents(rebuild: true);
            RefreshSimulationRows();
            RefreshActivityLocalization();
            LanguageChanged?.Invoke(_language);
            MarkSettingsDirty();
        };
        HookSettingsDirtyState();
        HookRatioShapingWarning();

        StyleButton(_checkUpdates, ButtonTone.Secondary, minWidth: 190);
        _checkUpdates.Content = "Check for updates";
        _checkUpdates.Click += async (_, _) => await CheckForUpdatesAsync(startup: false);
        StyleButton(_downloadUpdate, ButtonTone.Primary, minWidth: 170);
        _downloadUpdate.Content = "Download update";
        _downloadUpdate.IsVisible = false;
        _downloadUpdate.Click += async (_, _) => await InstallLatestUpdateAsync();
        ConfigureUpdateIndicator(_updateIndicator);
        _updateIndicatorIcon.Data = StreamGeometry.Parse(
            "M11 2h2v9.17l3.59-3.58L18 9l-6 6-6-6 1.41-1.41L11 11.17V2zM4 19h16v2H4z");
        _updateIndicatorIcon.Width = 17;
        _updateIndicatorIcon.Height = 17;
        _updateIndicatorIcon.HorizontalAlignment = HorizontalAlignment.Center;
        _updateIndicatorIcon.VerticalAlignment = VerticalAlignment.Center;
        // The download glyph has a heavier baseline (the tray line), so lift
        // it by one pixel for optical centering in the compact action slot.
        _updateIndicatorIcon.Margin = new Thickness(0, -1, 0, 1);
        _updateIndicatorIcon.Foreground = XRatioPalette.Accent;
        _updateIndicatorIcon.Cursor = new Cursor(StandardCursorType.Arrow);
        _updateIndicatorLabel.Text = UiText.UpdateIndicatorLabel(UiText.English);
        _updateIndicatorLabel.FontSize = 11;
        _updateIndicatorLabel.FontWeight = FontWeight.SemiBold;
        _updateIndicatorLabel.Foreground = XRatioPalette.OnAccent;
        _updateIndicatorLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _updateIndicatorLabel.VerticalAlignment = VerticalAlignment.Center;
        _updateIndicatorLabel.IsVisible = false;
        _updateIndicatorLabel.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        _updateIndicatorLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        _updateIndicatorLabel.Cursor = new Cursor(StandardCursorType.Arrow);
        var updateIndicatorContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Arrow),
            Children =
            {
                _updateIndicatorIcon,
                _updateIndicatorLabel
            }
        };
        _updateIndicator.Content = updateIndicatorContent;
        _updateIndicator.PointerEntered += (_, _) =>
        {
            _updateIndicatorPointerOver = true;
            RefreshUpdateIndicatorState();
        };
        _updateIndicator.PointerExited += (_, _) =>
        {
            _updateIndicatorPointerOver = false;
            RefreshUpdateIndicatorState();
        };
        _updateIndicator.GotFocus += (_, _) =>
        {
            _updateIndicatorFocused = true;
            RefreshUpdateIndicatorState();
        };
        _updateIndicator.LostFocus += (_, _) =>
        {
            _updateIndicatorFocused = false;
            RefreshUpdateIndicatorState();
        };
        _updateIndicator.Tag = "UpdateAction";
        _updateIndicator.IsVisible = false;
        _updateIndicator.Click += async (_, _) => await InstallLatestUpdateAsync();
        _updateStatus.Text = "Not checked yet";
        _updateStatus.Foreground = XRatioPalette.Muted;
        _updateStatus.FontSize = 12;
        _updateStatus.VerticalAlignment = VerticalAlignment.Center;
        _updateStatus.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _checkUpdatesOnStartup.Tag = "CheckUpdatesOnStartup";
        _checkUpdatesOnStartup.Content = "Check for updates at startup";
        ConfigureCheckBox(_checkUpdatesOnStartup);
        _checkUpdatesOnStartup.IsChecked = true;

        var versionDisplay = new Border
        {
            Background = XRatioPalette.AccentSoft,
            BorderBrush = XRatioPalette.Accent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(10, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Text = AppVersion.Display,
                Foreground = XRatioPalette.Accent,
                FontSize = 12.5,
                FontWeight = FontWeight.SemiBold,
                FontFeatures = XRatioPalette.TabularNumbers,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var updates = BuildSettingsSection(
            "Updates",
            ForPlatform(
                "Check GitHub and install a verified Windows update automatically when one is available.",
                "Check GitHub for a new version. The download opens in your browser."),
            BuildSettingsBody(
                new Grid
                {
                    Width = 190,
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    ColumnSpacing = 18,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Current version",
                            FontSize = 13,
                            Foreground = XRatioPalette.Ink,
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        Place(versionDisplay, column: 1)
                    }
                },
                new Grid
                {
                    Tag = "UpdateActions",
                    ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
                    ColumnSpacing = 12,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Children =
                    {
                        Place(_checkUpdates),
                        Place(_downloadUpdate, column: 1),
                        Place(_updateStatus, column: 2)
                    }
                },
                _checkUpdatesOnStartup),
            bottomPadding: 10);

        StyleButton(_restoreOnboarding, ButtonTone.Secondary, minWidth: 178);
        _restoreOnboarding.Tag = "RestoreOnboarding";
        _restoreOnboarding.Content = "Show onboarding again";
        _restoreOnboarding.Click += async (_, _) => await RestoreOnboardingAsync();
        _onboardingSettingsStatus.FontSize = 11.5;
        _onboardingSettingsStatus.Foreground = XRatioPalette.Muted;
        _onboardingSettingsStatus.VerticalAlignment = VerticalAlignment.Center;
        _onboardingSettingsStatus.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        var onboarding = BuildSettingsSection(
            "Onboarding",
            "Replay the guided setup at any time. Your completed steps stay checked.",
            BuildSettingsBody(
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 14,
                    Children =
                    {
                        _restoreOnboarding,
                        Place(_onboardingSettingsStatus, column: 1)
                    }
                }),
            bottomPadding: 10);

        var appearance = BuildSettingsSection(
            "Appearance",
            "Choose the visual mode and signal color for the XRatio control plane. Blue is the default; the hierarchy stays the same in all themes.",
            BuildSettingsBody(
                BuildFieldGrid(
                    ("Theme", (Control)_themeMode),
                    ("Accent color", (Control)_accentColor),
                    ("Tray icon", (Control)_trayIconStyle),
                    ("Language", (Control)_languageMode)),
                new TextBlock
                {
                    Text = "Choose the language used by the XRatio interface.",
                    Foreground = XRatioPalette.Muted,
                    FontSize = 11.5,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new TextBlock
                {
                    Text = "Color mode uses a red X when stopped and orange when paused; Monochrome keeps the whole icon neutral.",
                    Foreground = XRatioPalette.Muted,
                    FontSize = 11.5,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }));

        var connection = BuildSettingsSection(
            "Connection",
            "Use a free localhost port from 1 to 65534. Minimum leechers must be between 0 and 100.",
            BuildSettingsBody(
                BuildFieldGrid(
                    ("HTTP proxy port", (Control)_port),
                    ("Minimum leechers", (Control)_minimumPeers)),
                BuildToggleGroup(_onlyTrackers, _onlyLocal, _proxyDebugLogging)));

        var ratio = BuildSettingsSection(
            "Ratio shaping",
            "Minimum values must not exceed maximum values. Changing these values affects tracker reporting; use Pause or Stop for temporary control.",
            BuildFieldGrid(
                ("Upload/download multiplier min", (Control)_downloadRatioMin),
                ("Upload/download multiplier max", (Control)_downloadRatioMax),
                ("Upload/upload multiplier min", (Control)_uploadRatioMin),
                ("Upload/upload multiplier max", (Control)_uploadRatioMax),
                ("Boost maximum (KiB/s)", (Control)_boost),
                ("Boost chance (%)", (Control)_boostChance)));

        var announce = BuildSettingsSection(
            "Announce behavior",
            "Download reporting stays at zero. Pause suspends rewriting; Stop stops the proxy.",
            BuildToggleGroup(_noDownload, _pretendSeed));

        var resetSettings = BuildSettingsSection(
            "Reset to defaults",
            "Restores configurable settings to their defaults. Tracked torrents, statistics, onboarding progress and simulation sessions are preserved.",
            BuildSettingsBody(_settingsResetAction),
            bottomPadding: 10);
        resetSettings.Tag = "SettingsResetSection";

        var content = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(28, 24, 28, 0),
            MaxWidth = 820,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children =
            {
                BuildTabHeading("Settings", "Tune the proxy while keeping safe defaults."),
                onboarding,
                appearance,
                connection,
                ratio,
                announce,
                resetSettings,
                updates
            }
        };
        _settingsSaveStatus.Text = "Loading settings…";
        _settingsSaveStatus.FontSize = 12;
        _settingsSaveStatus.Foreground = XRatioPalette.Muted;
        _settingsSaveStatus.VerticalAlignment = VerticalAlignment.Center;
        var actionBar = new Border
        {
            Tag = "SettingsActionBar",
            Background = XRatioPalette.Topbar,
            BorderBrush = XRatioPalette.NavBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(14, 0, 0, 0),
            ClipToBounds = true,
            Padding = new Thickness(28, 10),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children = { _settingsSaveAction, _settingsSaveStatus }
            }
        };
        ApplySettingsTooltips();
        return new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Children =
            {
                ConfigureSettingsScroller(content),
                Place(actionBar, row: 1)
            }
        };
    }

    private ScrollViewer ConfigureSettingsScroller(Control content)
    {
        _settingsScroller.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _settingsScroller.Content = content;
        return _settingsScroller;
    }

    private void HookSettingsDirtyState()
    {
        foreach (var input in new[]
                 {
                     _port, _minimumPeers, _downloadRatioMin, _downloadRatioMax,
                     _uploadRatioMin, _uploadRatioMax, _boost, _boostChance
                 })
            // TextChanged is raised later, so loading the saved values could
            // look like an edit. The property change is immediate.
            input.PropertyChanged += (_, args) =>
            {
                if (args.Property == TextBox.TextProperty)
                    MarkSettingsDirty();
            };

        foreach (var checkBox in new[]
                 {
                     _onlyTrackers, _proxyDebugLogging, _noDownload, _pretendSeed,
                     _checkUpdatesOnStartup
                 })
            checkBox.PropertyChanged += (_, args) =>
            {
                if (args.Property == ToggleButton.IsCheckedProperty)
                    MarkSettingsDirty();
            };
    }

    private void HookRatioShapingWarning()
    {
        foreach (var input in new[]
                 {
                     _downloadRatioMin, _downloadRatioMax, _uploadRatioMin,
                     _uploadRatioMax, _boost, _boostChance
                 })
            input.GotFocus += (_, _) => _ = ConfirmRatioShapingEditAsync();
    }

    private async Task ConfirmRatioShapingEditAsync()
    {
        if (!_settingsLoaded || _ratioShapingWarningAcknowledged || _ratioShapingWarningShowing)
            return;

        _ratioShapingWarningShowing = true;
        try
        {
            if (await ConfirmDangerousActionAsync(
                    "Change ratio shaping",
                    "These values change the upload/download data XRatio announces to trackers. Change them only for an authorized, understood purpose; use Pause or Stop for temporary control.",
                    "I understand"))
            {
                _ratioShapingWarningAcknowledged = true;
                return;
            }

            FocusManager?.Focus(null, NavigationMethod.Pointer, KeyModifiers.None);
        }
        catch (Exception exception)
        {
            FocusManager?.Focus(null, NavigationMethod.Pointer, KeyModifiers.None);
            AddActivity($"Ratio shaping warning could not be shown: {exception.Message}", ActivityLevel.Warning);
        }
        finally
        {
            _ratioShapingWarningShowing = false;
        }
    }

    private void MarkSettingsDirty()
    {
        if (_suppressSettingsDirty || !_settingsLoaded)
            return;
        _settingsDirty = true;
        try
        {
            ValidateSettingsRanges(ReadForm()).Validate();
            _settingsSaveStatus.Text = L("Unsaved changes");
            _settingsSaveStatus.Foreground = XRatioPalette.Warning;
            _settingsSaveAction.IsEnabled = true;
        }
        catch (Exception exception)
        {
            _settingsSaveStatus.Text = L(FriendlyValidationMessage(exception));
            _settingsSaveStatus.Foreground = XRatioPalette.Danger;
            _settingsSaveAction.IsEnabled = false;
        }
    }

    private void MarkSettingsSaved()
    {
        _settingsDirty = false;
        _settingsSaveStatus.Text = L("All changes saved");
        _settingsSaveStatus.Foreground = XRatioPalette.Positive;
        _settingsSaveAction.IsEnabled = false;
        _settingsResetAction.IsEnabled = _settingsLoaded && !_settingsResetInProgress;
    }

    internal static XRatioSettings ResetConfigurableSettings(XRatioSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);

        var defaults = new XRatioSettings();
        return defaults with
        {
            // Configuration reset must not erase data collected by the proxy
            // or the user's simulation/onboarding state. Only the editable
            // settings represented by the Settings and Platform tabs return
            // to their model defaults.
            OnboardingDismissed = current.OnboardingDismissed,
            OnboardingCompletedSteps = current.OnboardingCompletedSteps,
            LifetimeRuntimeSeconds = current.LifetimeRuntimeSeconds,
            LifetimeActualDownloaded = current.LifetimeActualDownloaded,
            LifetimeActualUploaded = current.LifetimeActualUploaded,
            LifetimeReportedDownloaded = current.LifetimeReportedDownloaded,
            LifetimeReportedUploaded = current.LifetimeReportedUploaded,
            Sessions = current.Sessions,
            SimulationForm = current.SimulationForm,
            PersistedTorrents = current.PersistedTorrents
        };
    }

    private async Task ResetSettingsAsync()
    {
        if (!_settingsLoaded || _settingsResetInProgress)
            return;

        _settingsResetInProgress = true;
        try
        {
            if (!await ConfirmDangerousActionAsync(
                    "Reset settings",
                    "Reset all configurable settings to their defaults? Tracked torrent statistics, onboarding progress and simulation sessions will be preserved.",
                    "Reset settings"))
                return;

            _settings = ResetConfigurableSettings(_settings);
            _language = UiText.Normalize(_settings.Language);
            ApplyTheme(_settings.ThemeMode, _settings.AccentColor);
            _suppressSettingsDirty = true;
            try
            {
                PopulateForm(_settings);
            }
            finally
            {
                _suppressSettingsDirty = false;
            }

            ApplyLocalization();
            RefreshTorrents(rebuild: true);
            RefreshSimulationRows();
            RefreshActivityLocalization();
            LanguageChanged?.Invoke(_language);
            UpdateSimulationStopEditor();
            MarkSettingsDirty();
            await SaveAndApplyAsync();
            if (!_settingsDirty)
                AddActivity("Configuration reset to defaults.");
        }
        catch (Exception exception)
        {
            AddActivity($"Configuration error: {exception.Message}");
        }
        finally
        {
            _settingsResetInProgress = false;
            _settingsResetAction.IsEnabled = _settingsLoaded;
        }
    }

    internal static XRatioSettings ValidateSettingsRanges(XRatioSettings settings)
    {
        if (settings.UploadPerDownloadMinimum > settings.UploadPerDownloadMaximum)
            throw new ArgumentException("Upload/download minimum cannot exceed its maximum.");
        if (settings.UploadPerUploadMinimum > settings.UploadPerUploadMaximum)
            throw new ArgumentException("Upload/upload minimum cannot exceed its maximum.");
        return settings;
    }

    private static string FriendlyValidationMessage(Exception exception) => exception switch
    {
        ArgumentOutOfRangeException { ParamName: nameof(XRatioSettings.ListenPort) } =>
            "Proxy port must be between 1 and 65534.",
        ArgumentOutOfRangeException { ParamName: nameof(XRatioSettings.MinimumPeers) } =>
            "Minimum leechers must be between 0 and 100.",
        ArgumentOutOfRangeException { ParamName: nameof(XRatioSettings.BoostChancePercent) } =>
            "Boost chance must be between 0 and 100%.",
        ArgumentOutOfRangeException { ParamName: nameof(XRatioSettings) } =>
            "Multipliers and boost values cannot be negative.",
        _ => exception.Message
    };

    private async Task SaveAndApplyAsync()
    {
        try
        {
            var previousPort = _settings.ListenPort;
            var previousLocalOnly = _settings.OnlyLocalConnections;
            _settings = ValidateSettingsRanges(ReadForm()).Validate();
            await SaveSettingsAsync();
            if (_autostart.Capability.IsSupported)
                await _autostart.SetEnabledAsync(_settings.AutoStart);
            if (_proxy?.IsRunning == true &&
                (previousPort != _settings.ListenPort || previousLocalOnly != _settings.OnlyLocalConnections))
            {
                await StopProxyAsync();
                await StartProxyAsync();
            }
            UpdateTrayAvailabilityControls();
            NotifyRuntimeStateChanged();
            MarkSettingsSaved();
            ShowOnboarding();
            AddActivity("Configuration saved.");
        }
        catch (Exception exception)
        {
            _settingsSaveStatus.Text = L(FriendlyValidationMessage(exception));
            _settingsSaveStatus.Foreground = XRatioPalette.Danger;
            _settingsSaveAction.IsEnabled = _settingsDirty;
            AddActivity($"Configuration error: {exception.Message}");
        }
    }

    private void PopulateForm(XRatioSettings settings)
    {
        _themeMode.SelectedIndex = NormalizeThemeMode(settings.ThemeMode) switch
        {
            var mode when ThemePalette.IndexOf(mode) >= 0 => ThemePalette.IndexOf(mode),
            _ => 0
        };
        _accentColor.SelectedIndex = Math.Max(0, AccentPalette.IndexOf(NormalizeAccentColor(settings.AccentColor)));
        _trayIconStyle.SelectedIndex = Math.Max(
            0,
            Array.IndexOf(
                TrayIconStyles.ToArray(),
                NormalizeTrayIconStyle(settings.TrayIconStyle)));
        _languageMode.SelectedIndex = UiText.IndexOf(settings.Language);
        _port.Text = settings.ListenPort.ToString(CultureInfo.InvariantCulture);
        _minimumPeers.Text = settings.MinimumPeers.ToString(CultureInfo.InvariantCulture);
        _downloadRatioMin.Text = settings.UploadPerDownloadMinimum.ToString(CultureInfo.InvariantCulture);
        _downloadRatioMax.Text = settings.UploadPerDownloadMaximum.ToString(CultureInfo.InvariantCulture);
        _uploadRatioMin.Text = settings.UploadPerUploadMinimum.ToString(CultureInfo.InvariantCulture);
        _uploadRatioMax.Text = settings.UploadPerUploadMaximum.ToString(CultureInfo.InvariantCulture);
        _boost.Text = settings.BoostKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        _boostChance.Text = settings.BoostChancePercent.ToString(CultureInfo.InvariantCulture);
        _onlyTrackers.IsChecked = settings.OnlyTrackerTraffic;
        _onlyLocal.IsChecked = settings.OnlyLocalConnections;
        _proxyDebugLogging.IsChecked = settings.ProxyDebugLogging;
        _noDownload.IsChecked = true;
        _noDownload.IsEnabled = false;
        _pretendSeed.IsChecked = settings.PretendToSeed;
        _checkUpdatesOnStartup.IsChecked = settings.CheckUpdatesOnStartup;
        _autoStart.IsChecked = settings.AutoStart;
        // Keep the saved choice when the desktop has no notification area now.
        _showTrayIcon.IsChecked = settings.ShowTrayIcon;
        _startMinimized.IsChecked = settings.ShowTrayIcon && settings.StartMinimized;
        UpdateTrayAvailabilityControls();
    }

    private XRatioSettings ReadForm() => _settings with
    {
        ThemeMode = SelectedThemeMode(),
        AccentColor = SelectedAccentColor(),
        TrayIconStyle = NormalizeTrayIconStyle(
            _trayIconStyle.SelectedIndex >= 0 && _trayIconStyle.SelectedIndex < TrayIconStyles.Count
                ? TrayIconStyles[_trayIconStyle.SelectedIndex]
                : null),
        Language = UiText.Normalize(_language),
        ListenPort = ParseInt(_port, "HTTP proxy port"),
        MinimumPeers = ParseInt(_minimumPeers, "Minimum leechers"),
        UploadPerDownloadMinimum = ParseDouble(_downloadRatioMin, "Upload/download minimum"),
        UploadPerDownloadMaximum = ParseDouble(_downloadRatioMax, "Upload/download maximum"),
        UploadPerUploadMinimum = ParseDouble(_uploadRatioMin, "Upload/upload minimum"),
        UploadPerUploadMaximum = ParseDouble(_uploadRatioMax, "Upload/upload maximum"),
        BoostKiBPerSecond = ParseDouble(_boost, "Boost"),
        BoostChancePercent = ParseInt(_boostChance, "Boost chance"),
        OnlyTrackerTraffic = _onlyTrackers.IsChecked == true,
        OnlyLocalConnections = true,
        ProxyDebugLogging = _proxyDebugLogging.IsChecked == true,
        ReportDownloadAsZero = true,
        PretendToSeed = _pretendSeed.IsChecked == true,
        CheckUpdatesOnStartup = _checkUpdatesOnStartup.IsChecked == true,
        AutoStart = _autoStart.IsChecked == true,
        ShowTrayIcon = _showTrayIcon.IsChecked == true,
        StartMinimized = _showTrayIcon.IsChecked == true && _startMinimized.IsChecked == true
    };

    private bool IsTrayAvailable() => _trayAvailable;

    /// <summary>
    /// Follows the notification area of the desktop. A hidden window comes back
    /// when it disappears, because nothing else could reopen it.
    /// </summary>
    internal void SetTrayAvailability(bool available)
    {
        var firstProbe = !_trayProbed;
        _trayProbed = true;
        if (_exiting || _trayAvailable == available)
            return;

        _trayAvailable = available;
        UpdateTrayAvailabilityControls();
        if (!available && !IsVisible)
            ShowFromTray();
        else if (available && firstProbe && _startupCompleted)
            HideAfterStartup();
    }

    private void UpdateTrayAvailabilityControls()
    {
        _showTrayIcon.IsEnabled = IsTrayAvailable();
        _hide.IsVisible = IsTrayAvailable() && _settings.ShowTrayIcon;
        _startMinimized.IsEnabled = IsTrayAvailable() && _showTrayIcon.IsChecked == true;
    }

    private static int ParseInt(TextBox input, string name) =>
        int.TryParse(input.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new ArgumentException($"{name} must be an integer.");

    private static double ParseDouble(TextBox input, string name)
    {
        if (!double.TryParse(input.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !double.IsFinite(value))
        {
            throw new ArgumentException($"{name} must be a finite number using '.' as decimal separator.");
        }
        return value;
    }

    private static double ParseRequiredPositiveDouble(TextBox input, string name)
    {
        var value = ParseDouble(input, name);
        if (value <= 0)
            throw new ArgumentOutOfRangeException(name, $"{name} must be greater than zero.");
        return value;
    }

    internal static TimeSpan ResolveSimulationTimerDuration(double value, string? unit)
    {
        if (!double.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Timer duration must be greater than zero.");

        var duration = NormalizeSimulationTimerUnit(unit) == SimulationTimerHours
            ? TimeSpan.FromHours(value)
            : TimeSpan.FromMinutes(value);
        return duration > TimeSpan.Zero
            ? duration
            : throw new ArgumentOutOfRangeException(nameof(value), "Timer duration is too small.");
    }

    private static long MiBToBytes(double value, string name) =>
        value <= 0
            ? throw new ArgumentOutOfRangeException(name, $"{name} must be greater than zero.")
            : checked((long)Math.Round(value * 1024 * 1024));

    private static Uri? ParseOptionalUri(TextBox input, string name)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
            return null;
        return Uri.TryCreate(input.Text.Trim(), UriKind.Absolute, out var uri)
            ? uri
            : throw new ArgumentException($"{name} must be an absolute URI.");
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
