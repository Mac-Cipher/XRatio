using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using XRatio.Core.Configuration;
using XRatio.Core.Simulation;
using XRatio.Core.Torrents;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildSimulationTab()
    {
        ConfigureTextBox(_torrentPath, "Select a .torrent file");
        _torrentPath.IsReadOnly = true;
        _torrentPath.Width = double.NaN;
        _torrentPath.MinWidth = 0;
        _torrentPath.HorizontalAlignment = HorizontalAlignment.Stretch;
        ConfigureTextBox(_simulationInfoHash, "Info hash");
        ConfigureTextBox(_simulationInfoSize, "Size");
        ConfigureTextBox(_simulationAccountName, "Optional");
        _simulationAccountName.MaxLength = 128;
        _simulationInfoHash.IsReadOnly = true;
        _simulationInfoSize.IsReadOnly = true;
        _simulationInfoHash.Width = double.NaN;
        _simulationInfoHash.MinWidth = 0;
        _simulationInfoHash.HorizontalAlignment = HorizontalAlignment.Stretch;
        _simulationInfoSize.Width = 120;
        _simulationInfoSize.MinWidth = 120;
        ConfigureTextBox(_simulationUploadRate, SimulationDefaults.UploadKiBPerSecond.ToString(CultureInfo.InvariantCulture));
        ConfigureTextBox(_simulationDownloadRate, SimulationDefaults.DownloadKiBPerSecond.ToString(CultureInfo.InvariantCulture));
        ConfigureTextBox(_simulationCompleted, SimulationDefaults.InitialCompletedPercent.ToString(CultureInfo.InvariantCulture));
        ConfigureSimulationSpeedInput(_simulationRandomUploadMin, SimulationDefaults.RandomUploadMinimumKiBPerSecond.ToString(CultureInfo.InvariantCulture));
        ConfigureSimulationSpeedInput(_simulationRandomUploadMax, SimulationDefaults.RandomUploadMaximumKiBPerSecond.ToString(CultureInfo.InvariantCulture));
        ConfigureSimulationSpeedInput(_simulationRandomDownloadMin, SimulationDefaults.RandomDownloadMinimumKiBPerSecond.ToString(CultureInfo.InvariantCulture));
        ConfigureSimulationSpeedInput(_simulationRandomDownloadMax, SimulationDefaults.RandomDownloadMaximumKiBPerSecond.ToString(CultureInfo.InvariantCulture));
        ConfigureCheckBox(_simulationRandomUpload);
        ConfigureCheckBox(_simulationRandomDownload);
        _simulationRandomUpload.Content = "+ Random values";
        _simulationRandomDownload.Content = "+ Random values";
        _simulationUploadRate.Text = SimulationDefaults.UploadKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        _simulationDownloadRate.Text = SimulationDefaults.DownloadKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        _simulationCompleted.Text = SimulationDefaults.InitialCompletedPercent.ToString(CultureInfo.InvariantCulture);
        _simulationRandomUpload.IsChecked = true;
        _simulationRandomDownload.IsChecked = true;
        _simulationRandomUploadMin.Text = SimulationDefaults.RandomUploadMinimumKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        _simulationRandomUploadMax.Text = SimulationDefaults.RandomUploadMaximumKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        _simulationRandomDownloadMin.Text = SimulationDefaults.RandomDownloadMinimumKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        _simulationRandomDownloadMax.Text = SimulationDefaults.RandomDownloadMaximumKiBPerSecond.ToString(CultureInfo.InvariantCulture);
        ConfigureTextBox(_simulationPort, "6881");
        ConfigureTextBox(_simulationNumWant, "200");
        ConfigureTextBox(_simulationAnnounceInterval, "1800");
        ConfigureTextBox(_simulationStopValue, "Duration");
        ConfigureTextBox(_simulationProxyAddress, "http://127.0.0.1:8080");
        ConfigureTextBox(_simulationProxyUsername, "Optional");
        _simulationPort.Text = "6881";
        _simulationNumWant.Text = "200";
        _simulationAnnounceInterval.Text = "1800";
        _simulationStopValue.IsEnabled = false;
        ConfigureComboBox(_simulationTracker, 320);
        _simulationTracker.Width = double.NaN;
        _simulationTracker.HorizontalAlignment = HorizontalAlignment.Stretch;
        _simulationRevealPrivateValues.Content = "Show full path and tracker URL";
        ConfigureCheckBox(_simulationRevealPrivateValues);
        _simulationRevealPrivateValues.IsChecked = false;
        _simulationRevealPrivateValues.PropertyChanged += (_, args) =>
        {
            if (args.Property == ToggleButton.IsCheckedProperty)
                UpdateSimulationPrivacyDisplay();
        };
        UpdateSimulationPrivacyDisplay();
        ConfigureComboBox(_simulationClient, 220);
        ConfigureComboBox(_simulationStopMode, 180);
        BuildSimulationTimerUnitSelector();
        ConfigureCompactSimulationControls(
            _torrentPath,
            _simulationAccountName,
            _simulationInfoHash,
            _simulationInfoSize,
            _simulationUploadRate,
            _simulationDownloadRate,
            _simulationCompleted,
            _simulationRandomUploadMin,
            _simulationRandomUploadMax,
            _simulationRandomDownloadMin,
            _simulationRandomDownloadMax,
            _simulationPort,
            _simulationNumWant,
            _simulationAnnounceInterval,
            _simulationStopValue,
            _simulationStopHint,
            _simulationProxyAddress,
            _simulationProxyUsername,
            _simulationTracker,
            _simulationClient,
            _simulationStopMode,
            _simulationRandomUpload,
            _simulationRandomDownload);
        _simulationAccountName.Width = 180;
        _simulationAccountName.MinWidth = 180;
        _simulationAccountName.MaxWidth = 180;
        _simulationAccountName.HorizontalAlignment = HorizontalAlignment.Left;
        _simulationClient.ItemsSource = ClientProfileCatalog.All.Select(profile => profile.DisplayName).ToArray();
        _simulationClient.SelectedIndex = ClientProfileCatalog.All
            .Select((profile, index) => (profile, index))
            .First(item => item.profile.Id == SimulationDefaults.ClientProfileId)
            .index;
        _simulationStopMode.ItemsSource = new[]
        {
            "Never",
            "Timer",
            "Uploaded MiB",
            "Downloaded MiB",
            "Ratio"
        };
        _simulationStopMode.SelectedIndex = 0;
        _simulationStopMode.SelectionChanged += (_, _) => UpdateSimulationStopEditor();
        UpdateSimulationStopEditor();

        var choose = CreateButton("Browse…", ButtonTone.Primary, 96);
        choose.Click += async (_, _) => await ChooseTorrentAsync();
        _simulationAddAction.Content = "Add session";
        StyleButton(_simulationAddAction, ButtonTone.Primary, 112);
        _simulationAddAction.Click += async (_, _) => await AddSimulationAsync();
        _simulationAddFeedback.FontSize = 11;
        _simulationAddFeedback.Foreground = XRatioPalette.Muted;
        _simulationAddFeedback.VerticalAlignment = VerticalAlignment.Center;
        _simulationAddFeedback.TextTrimming = TextTrimming.CharacterEllipsis;
        var fileRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Children = { _torrentPath, Place(choose, column: 1) }
        };
        var torrentFile = BuildCompactGroup(
            "Torrent file",
            new StackPanel
            {
                Spacing = 4,
                Children = { fileRow, _simulationRevealPrivateValues }
            });
        var torrentInfo = BuildCompactGroup(
            "Torrent info",
            new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    BuildCompactFieldRow("Account", _simulationAccountName),
                    BuildCompactFieldRow("Tracker", _simulationTracker),
                    BuildTorrentIdentityRow(),
                    new TextBlock
                    {
                        Text = "The account label stays local; the tracker name is read automatically from the announce URL.",
                        FontSize = 10,
                        Foreground = XRatioPalette.Muted,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    }
                }
            });
        var speeds = BuildCompactGroup(
            "Speed options",
            new StackPanel
            {
                Spacing = 6,
                Children =
                {
                BuildSimulationSpeedRow(
                    "Upload speed (kB/s)",
                    _simulationUploadRate,
                    _simulationRandomUpload,
                    _simulationRandomUploadMin,
                    _simulationRandomUploadMax),
                BuildSimulationSpeedRow(
                    "Download speed (kB/s)",
                    _simulationDownloadRate,
                    _simulationRandomDownload,
                    _simulationRandomDownloadMin,
                    _simulationRandomDownloadMax)
                }
            });
        var options = BuildCompactGroup("Options", BuildSimulationOptionsGrid());
        var safetyNote = new TextBlock
        {
            Text = "The tracker is contacted only after the session is added and Start is pressed.",
            FontSize = 11.5,
            Foreground = XRatioPalette.Muted,
            Margin = new Thickness(2, 2, 0, 0)
        };
        var main = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(0, 6, 0, 10),
            Children = { torrentFile, torrentInfo, speeds, options, safetyNote }
        };
        var advanced = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(0, 6, 0, 10),
            Children =
            {
                BuildCompactGroup(
                    "Tracker identity",
                    BuildFieldGrid(
                        ("Listening port", _simulationPort),
                        ("Peers requested", _simulationNumWant))),
                BuildCompactGroup(
                    "Outbound proxy",
                    BuildFieldGrid(
                        ("Proxy address", _simulationProxyAddress),
                        ("Proxy username", _simulationProxyUsername)))
            }
        };
        var modeTabs = new TabControl
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Items =
            {
                new TabItem
                {
                    Header = "Main",
                    Content = BuildVerticalSimulationScroller(main),
                    Padding = new Thickness(12, 6, 12, 0)
                },
                new TabItem
                {
                    Header = "Advanced",
                    Content = BuildVerticalSimulationScroller(advanced),
                    Padding = new Thickness(12, 6, 12, 0)
                }
            }
        };

        ConfigureList(_simulations);
        _simulations.ClipToBounds = true;
        ScrollViewer.SetHorizontalScrollBarVisibility(_simulations, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(_simulations, ScrollBarVisibility.Auto);
        _simulations.SelectionChanged += (_, _) => UpdateSimulationActionState();
        _simulationsEmptyState.IsHitTestVisible = false;
        _simulationsEmptyState.HorizontalAlignment = HorizontalAlignment.Center;
        _simulationsEmptyState.VerticalAlignment = VerticalAlignment.Center;
        _simulationsEmptyState.Spacing = 5;
        _simulationsEmptyState.Children.Add(new TextBlock
        {
            Text = "No simulation sessions",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = XRatioPalette.Ink,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        _simulationsEmptyState.Children.Add(new TextBlock
        {
            Text = "Choose a .torrent, configure its announce profile, then add a session.",
            FontSize = 12,
            Foreground = XRatioPalette.Muted,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 300,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        _simulationPrimaryAction.Content = "▶  Start";
        StyleButton(_simulationPrimaryAction, ButtonTone.Primary, 112);
        _simulationUpdateAction.Content = "Manual update";
        StyleButton(_simulationUpdateAction, ButtonTone.Secondary, 128);
        _simulationRemoveAction.Content = "Remove…";
        StyleButton(_simulationRemoveAction, ButtonTone.Danger, 104);
        _simulationPrimaryAction.Click += async (_, _) => await ToggleSelectedSimulationAsync();
        _simulationUpdateAction.Click += async (_, _) => await UpdateSelectedSimulationAsync();
        _simulationRemoveAction.Click += async (_, _) => await RemoveSelectedSimulationAsync();
        _simulationActions.ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto");
        _simulationActions.RowDefinitions = new RowDefinitions("Auto");
        _simulationActions.ColumnSpacing = 8;
        _simulationActions.Children.Add(Place(_simulationPrimaryAction));
        _simulationActions.Children.Add(Place(_simulationUpdateAction, column: 1));
        _simulationActions.Children.Add(Place(_simulationRemoveAction, column: 2));
        _simulationActions.IsEnabled = false;
        _simulationActions.HorizontalAlignment = HorizontalAlignment.Right;
        var resizeSplitter = new Border
        {
            Tag = "SimulationSessionsResizeSplitter",
            Height = 6,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(0),
            Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
            ZIndex = 10
        };
        var simulationSessionsHeader = new Border
        {
            Tag = "SimulationSessionsHeader",
            Background = XRatioPalette.AccentSoft,
            BorderBrush = XRatioPalette.SectionBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(16, 0, 16, 0),
            Height = SimulationSessionsHeaderHeight,
            MinHeight = SimulationSessionsHeaderHeight,
            MaxHeight = SimulationSessionsHeaderHeight,
            ClipToBounds = true,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new Border
                    {
                        Width = 4,
                        Height = 18,
                        CornerRadius = new CornerRadius(2),
                        Background = XRatioPalette.Accent,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    new TextBlock
                    {
                        Tag = "SimulationSessionsLabel",
                        Text = "Simulation sessions",
                        FontSize = 12.5,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = XRatioPalette.Ink,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };
        var sessions = new Border
        {
            Tag = "SimulationSessionsListSurface",
            Background = XRatioPalette.Surface,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(0),
            Height = _simulationSessionsHeight,
            MinHeight = _simulationSessionsHeight,
            MaxHeight = _simulationSessionsHeight,
            VerticalAlignment = VerticalAlignment.Stretch,
            ClipToBounds = true,
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions($"{SimulationSessionsHeaderHeight},*"),
                RowSpacing = 0,
                ClipToBounds = true,
                Children =
                {
                    simulationSessionsHeader,
                    Place(new Border
                    {
                        Tag = "SimulationSessionsBody",
                        Background = XRatioPalette.Surface,
                        Padding = new Thickness(16, 12),
                        ClipToBounds = true,
                        Child = new Grid
                        {
                            ClipToBounds = true,
                            Children = { _simulations, _simulationsEmptyState }
                        }
                    }, row: 1)
                }
            }
        };
        var commandBar = new Grid
        {
            Tag = "SimulationCommandBar",
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 12,
            Margin = new Thickness(0),
            Children =
            {
                _simulationAddAction,
                Place(_simulationAddFeedback, column: 1),
                Place(_simulationActions, column: 2)
            }
        };
        var commandFooter = new Border
        {
            Tag = "SimulationSessionsCommandFooter",
            Background = XRatioPalette.MetricSurface,
            BorderBrush = XRatioPalette.SectionBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(14, 10, 14, 12),
            ClipToBounds = true,
            Child = commandBar
        };
        var sessionsRowDefinition = new RowDefinition(_simulationSessionsHeight, GridUnitType.Pixel);
        var simulationSessionsPanel = new Border
        {
            Tag = "SimulationSessionsSurface",
            Background = XRatioPalette.SurfaceRaised,
            BorderBrush = XRatioPalette.SectionBorder,
            BorderThickness = new Thickness(1, 1, 1, 0),
            CornerRadius = new CornerRadius(0),
            Margin = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            ClipToBounds = true,
            Child = new Grid
            {
                RowDefinitions = [sessionsRowDefinition, new RowDefinition(GridLength.Auto)],
                RowSpacing = 0,
                Children =
                {
                    sessions,
                    Place(commandFooter, row: 1),
                    resizeSplitter
                }
            }
        };

        Point dragStartPoint = default;
        double dragStartHeight = 0;

        resizeSplitter.PointerPressed += (_, args) =>
        {
            if (args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                _isDraggingSimulationSessions = true;
                dragStartPoint = args.GetPosition(this);
                dragStartHeight = _simulationSessionsHeight;
                args.Pointer.Capture(resizeSplitter);
                args.Handled = true;
            }
        };

        resizeSplitter.PointerMoved += (_, args) =>
        {
            if (_isDraggingSimulationSessions)
            {
                var currentPoint = args.GetPosition(this);
                var deltaY = dragStartPoint.Y - currentPoint.Y;
                var minHeight = 90.0;
                var currentWindowHeight = Bounds.Height > 0 ? Bounds.Height : Height;
                var maxHeight = Math.Max(minHeight, currentWindowHeight - 240.0);
                var newHeight = Math.Clamp(dragStartHeight + deltaY, minHeight, maxHeight);

                _simulationSessionsHeight = newHeight;
                sessions.Height = newHeight;
                sessions.MinHeight = newHeight;
                sessions.MaxHeight = newHeight;
                sessionsRowDefinition.Height = new GridLength(newHeight, GridUnitType.Pixel);
                args.Handled = true;
            }
        };

        resizeSplitter.PointerReleased += (_, args) =>
        {
            if (_isDraggingSimulationSessions)
            {
                _isDraggingSimulationSessions = false;
                args.Pointer.Capture(null);
                args.Handled = true;
            }
        };

        resizeSplitter.PointerCaptureLost += (_, _) =>
        {
            _isDraggingSimulationSessions = false;
        };

        SizeChanged += (_, args) =>
        {
            var maxSessionsHeight = Math.Max(90.0, args.NewSize.Height - 240.0);
            if (_simulationSessionsHeight > maxSessionsHeight)
            {
                _simulationSessionsHeight = maxSessionsHeight;
                sessions.Height = maxSessionsHeight;
                sessions.MinHeight = maxSessionsHeight;
                sessions.MaxHeight = maxSessionsHeight;
                sessionsRowDefinition.Height = new GridLength(maxSessionsHeight, GridUnitType.Pixel);
            }
        };
        HookSimulationFormPersistence();
        return new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(16, 10, 16, 0),
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("*,Auto"),
                RowSpacing = 0,
                Children =
                {
                    modeTabs,
                    Place(simulationSessionsPanel, row: 1)
                }
            }
        };
    }

    private async Task ChooseTorrentAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L("Choose a torrent"),
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(L("BitTorrent metadata")) { Patterns = ["*.torrent"] }
            ]
        });
        if (files.Count == 0)
            return;
        try
        {
            _pendingTorrent = TorrentMetadata.Load(files[0].Path.LocalPath);
            _torrentPath.Tag = _pendingTorrent.SourcePath;
            UpdateSimulationPrivacyDisplay();
            _simulationTracker.ItemsSource = _pendingTorrent.Trackers.Select(uri => uri.AbsoluteUri).ToArray();
            _simulationTracker.SelectedIndex = 0;
            _simulationInfoHash.Text = _pendingTorrent.InfoHashHex;
            _simulationInfoSize.Text = FormatBytes(_pendingTorrent.TotalSize);
            AddActivity($"Loaded torrent: {_pendingTorrent.Name} · {FormatBytes(_pendingTorrent.TotalSize)} · {_pendingTorrent.Trackers.Count} tracker(s).");
        }
        catch (Exception exception)
        {
            _pendingTorrent = null;
            _torrentPath.Tag = null;
            _torrentPath.Text = string.Empty;
            _simulationTracker.ItemsSource = null;
            _simulationInfoHash.Text = string.Empty;
            _simulationInfoSize.Text = string.Empty;
            AddActivity($"Torrent import failed: {exception.Message}");
        }
    }

    private void UpdateSimulationPrivacyDisplay()
    {
        var reveal = _simulationRevealPrivateValues.IsChecked == true;
        _simulationTracker.ItemTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock
        {
            Text = reveal ? value : MaskTrackerUrl(value),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        if (_torrentPath.Tag is string path)
            _torrentPath.Text = reveal ? path : MaskLocalPath(path);
    }

    private void HookSimulationFormPersistence()
    {
        foreach (var input in new[]
                 {
            _torrentPath,
            _simulationAccountName,
            _simulationUploadRate,
                     _simulationDownloadRate,
                     _simulationCompleted,
                     _simulationRandomUploadMin,
                     _simulationRandomUploadMax,
                     _simulationRandomDownloadMin,
                     _simulationRandomDownloadMax,
                     _simulationPort,
                     _simulationNumWant,
                     _simulationAnnounceInterval,
                     _simulationStopValue,
            _simulationProxyAddress,
            _simulationProxyUsername
                 })
            input.TextChanged += (_, _) =>
            {
                if (input == _simulationCompleted && _settingsLoaded && !_restoringSimulationForm)
                    _simulationCompletedCustomized = true;
                QueueSimulationFormPersistence();
            };

        foreach (var checkBox in new[] { _simulationRandomUpload, _simulationRandomDownload })
            checkBox.PropertyChanged += (_, args) =>
            {
                if (args.Property == ToggleButton.IsCheckedProperty)
                    QueueSimulationFormPersistence();
            };

        foreach (var comboBox in new[] { _simulationTracker, _simulationClient, _simulationStopMode })
            comboBox.SelectionChanged += (_, _) => QueueSimulationFormPersistence();
    }

    private SimulationFormSettings CaptureSimulationFormSettings()
    {
        var clientProfileId = _simulationClient.SelectedIndex is >= 0 and < int.MaxValue &&
                              _simulationClient.SelectedIndex < ClientProfileCatalog.All.Count
            ? ClientProfileCatalog.All[_simulationClient.SelectedIndex].Id
            : SimulationDefaults.ClientProfileId;
        return new SimulationFormSettings
        {
            TorrentPath = NullIfWhiteSpace(_torrentPath.Tag as string ?? _torrentPath.Text),
            Tracker = _simulationTracker.SelectedItem as string,
            AccountName = _simulationAccountName.Text ?? string.Empty,
            ClientProfileId = clientProfileId,
            UploadKiBPerSecond = _simulationUploadRate.Text ?? string.Empty,
            DownloadKiBPerSecond = _simulationDownloadRate.Text ?? string.Empty,
            RandomUploadEnabled = _simulationRandomUpload.IsChecked == true,
            RandomUploadMinimumKiBPerSecond = _simulationRandomUploadMin.Text ?? string.Empty,
            RandomUploadMaximumKiBPerSecond = _simulationRandomUploadMax.Text ?? string.Empty,
            RandomDownloadEnabled = _simulationRandomDownload.IsChecked == true,
            RandomDownloadMinimumKiBPerSecond = _simulationRandomDownloadMin.Text ?? string.Empty,
            RandomDownloadMaximumKiBPerSecond = _simulationRandomDownloadMax.Text ?? string.Empty,
            CompletedPercent = _simulationCompleted.Text ?? string.Empty,
            CompletedPercentCustomized = _simulationCompletedCustomized,
            ListeningPort = _simulationPort.Text ?? string.Empty,
            PeersRequested = _simulationNumWant.Text ?? string.Empty,
            AnnounceIntervalSeconds = _simulationAnnounceInterval.Text ?? string.Empty,
            StopMode = Math.Clamp(_simulationStopMode.SelectedIndex, 0, 4),
            StopValue = _simulationStopValue.Text ?? string.Empty,
            StopTimerUnit = _simulationTimerUnit,
            ProxyAddress = _simulationProxyAddress.Text ?? string.Empty,
            ProxyUsername = _simulationProxyUsername.Text ?? string.Empty
        };
    }

    private async Task RestoreSimulationFormAsync(SimulationFormSettings settings)
    {
        _restoringSimulationForm = true;
        try
        {
            _simulationUploadRate.Text = settings.UploadKiBPerSecond;
            _simulationDownloadRate.Text = settings.DownloadKiBPerSecond;
            _simulationAccountName.Text = settings.AccountName;
            _simulationRandomUpload.IsChecked = settings.RandomUploadEnabled;
            _simulationRandomUploadMin.Text = settings.RandomUploadMinimumKiBPerSecond;
            _simulationRandomUploadMax.Text = settings.RandomUploadMaximumKiBPerSecond;
            _simulationRandomDownload.IsChecked = settings.RandomDownloadEnabled;
            _simulationRandomDownloadMin.Text = settings.RandomDownloadMinimumKiBPerSecond;
            _simulationRandomDownloadMax.Text = settings.RandomDownloadMaximumKiBPerSecond;
            _simulationCompletedCustomized = ResolveSimulationCompletedPercentCustomized(settings);
            _simulationCompleted.Text = ResolveSimulationCompletedPercent(settings);
            _simulationPort.Text = settings.ListeningPort;
            _simulationNumWant.Text = settings.PeersRequested;
            _simulationAnnounceInterval.Text = settings.AnnounceIntervalSeconds;
            _simulationStopMode.SelectedIndex = Math.Clamp(settings.StopMode, 0, 4);
            _simulationStopValue.Text = settings.StopValue;
            SetSimulationTimerUnit(settings.StopTimerUnit, persist: false);
            UpdateSimulationStopEditor();
            _simulationProxyAddress.Text = settings.ProxyAddress;
            _simulationProxyUsername.Text = settings.ProxyUsername;

            var clientIndex = ClientProfileCatalog.All
                .Select((profile, index) => (profile, index))
                .FirstOrDefault(item => item.profile.Id == settings.ClientProfileId)
                .index;
            _simulationClient.SelectedIndex = clientIndex;

            if (!string.IsNullOrWhiteSpace(settings.TorrentPath) && File.Exists(settings.TorrentPath))
            {
                _pendingTorrent = TorrentMetadata.Load(settings.TorrentPath);
                _torrentPath.Tag = _pendingTorrent.SourcePath;
                UpdateSimulationPrivacyDisplay();
                var trackers = _pendingTorrent.Trackers.Select(uri => uri.AbsoluteUri).ToArray();
                _simulationTracker.ItemsSource = trackers;
                _simulationTracker.SelectedIndex = Math.Max(0, Array.IndexOf(trackers, settings.Tracker));
                _simulationInfoHash.Text = _pendingTorrent.InfoHashHex;
                _simulationInfoSize.Text = FormatBytes(_pendingTorrent.TotalSize);
            }
        }
        catch (Exception exception)
        {
            AddActivity($"Could not restore simulation form: {exception.Message}");
        }
        finally
        {
            _restoringSimulationForm = false;
        }

        await Task.CompletedTask;
    }

    internal static string ResolveSimulationCompletedPercent(SimulationFormSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var defaultValue = SimulationDefaults.InitialCompletedPercent.ToString(CultureInfo.InvariantCulture);
        return ResolveSimulationCompletedPercentCustomized(settings) &&
               !string.IsNullOrWhiteSpace(settings.CompletedPercent)
            ? settings.CompletedPercent
            : defaultValue;
    }

    private static bool ResolveSimulationCompletedPercentCustomized(SimulationFormSettings settings)
    {
        if (settings.CompletedPercentCustomized)
            return true;

        // Settings written before the default changed to 0 have no marker. Treat
        // their old 100% value (or an invalid/empty value) as the untouched default,
        // while preserving other valid values a user may have chosen.
        return !IsLegacySimulationCompletedPercent(settings.CompletedPercent);
    }

    private static bool IsLegacySimulationCompletedPercent(string? value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ||
            !double.IsFinite(parsed) ||
            parsed is < 0 or > 100)
            return true;

        return parsed == 100;
    }

    private void QueueSimulationFormPersistence()
    {
        if (!_settingsLoaded || _restoringSimulationForm || _exiting)
            return;

        _settings = _settings with { SimulationForm = CaptureSimulationFormSettings() };
        _simulationFormSaveCancellation?.Cancel();
        _simulationFormSaveCancellation?.Dispose();
        _simulationFormSaveCancellation = new CancellationTokenSource();
        _ = PersistSimulationFormAfterDelayAsync(_simulationFormSaveCancellation.Token);
    }

    private async Task PersistSimulationFormAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(300, cancellationToken);
            await _settingsSaveGate.WaitAsync(cancellationToken);
            try
            {
                await _store.SaveAsync(_settings, cancellationToken);
            }
            finally
            {
                _settingsSaveGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Dispatcher.UIThread.Post(() => AddActivity($"Simulation settings persistence error: {exception.Message}"));
        }
    }

    private async Task AddSimulationAsync()
    {
        SimulationEntry? addedEntry = null;
        try
        {
            if (_pendingTorrent is null)
                throw new InvalidOperationException("Choose a .torrent file first.");
            if (_simulationTracker.SelectedItem is not string trackerText ||
                !Uri.TryCreate(trackerText, UriKind.Absolute, out var tracker))
                throw new InvalidOperationException("Choose a tracker.");
            if (_simulationClient.SelectedIndex < 0 || _simulationClient.SelectedIndex >= ClientProfileCatalog.All.Count)
                throw new InvalidOperationException("Choose a client profile.");

            var stopMode = _simulationStopMode.SelectedIndex;
            var stopValue = stopMode > 0
                ? ParseRequiredPositiveDouble(_simulationStopValue, "Stop value")
                : (double?)null;

            var options = new SimulationOptions
            {
                Torrent = _pendingTorrent,
                Tracker = tracker,
                AccountName = NullIfWhiteSpace(_simulationAccountName.Text),
                ClientProfileId = ClientProfileCatalog.All[_simulationClient.SelectedIndex].Id,
                UploadBytesPerSecond = ParseKiBPerSecond(_simulationUploadRate, "Upload rate"),
                DownloadBytesPerSecond = ParseKiBPerSecond(_simulationDownloadRate, "Download rate"),
                RandomUploadEnabled = _simulationRandomUpload.IsChecked == true,
                RandomUploadMinimumBytesPerSecond = ParseKiBPerSecond(_simulationRandomUploadMin, "Minimum random upload"),
                RandomUploadMaximumBytesPerSecond = ParseKiBPerSecond(_simulationRandomUploadMax, "Maximum random upload"),
                RandomDownloadEnabled = _simulationRandomDownload.IsChecked == true,
                RandomDownloadMinimumBytesPerSecond = ParseKiBPerSecond(_simulationRandomDownloadMin, "Minimum random download"),
                RandomDownloadMaximumBytesPerSecond = ParseKiBPerSecond(_simulationRandomDownloadMax, "Maximum random download"),
                InitialCompletedPercent = ParseDouble(_simulationCompleted, "Completed percentage"),
                Port = ParseInt(_simulationPort, "Listening port"),
                NumWant = ParseInt(_simulationNumWant, "Peers requested"),
                AnnounceIntervalSeconds = ParseInt(_simulationAnnounceInterval, "Update interval"),
                MaximumRuntime = stopMode == SimulationTimerStopMode
                    ? ResolveSimulationTimerDuration(stopValue!.Value, _simulationTimerUnit)
                    : null,
                MaximumUploadedBytes = stopMode == 2 ? MiBToBytes(stopValue!.Value, "Stop value") : null,
                MaximumDownloadedBytes = stopMode == 3 ? MiBToBytes(stopValue!.Value, "Stop value") : null,
                MaximumRatio = stopMode == 4 ? stopValue : null,
                Proxy = new SimulationProxyOptions
                {
                    Address = ParseOptionalUri(_simulationProxyAddress, "Proxy address"),
                    Username = NullIfWhiteSpace(_simulationProxyUsername.Text)
                }
            }.Validate();
            var savedOptions = SavedSimulationSession.FromOptions(options);
            var existingEntry = _simulationEntries.Values.FirstOrDefault(entry =>
                SavedSimulationSession.FromOptions(entry.Options) == savedOptions);
            if (existingEntry is not null)
            {
                RefreshSimulationRows(existingEntry.Session.Id);
                ShowSimulationAddFeedback(ExistingSimulationFeedback, XRatioPalette.Warning);
                AddActivity("This exact simulation already exists; selected the existing session.");
                return;
            }
            addedEntry = AddSimulationEntry(options);
            await PersistSimulationsAsync();
            ShowSimulationAddFeedback("Session added.", XRatioPalette.Positive);
            AddActivity($"Simulation added: {options.Torrent.Name}. Press Start to contact the tracker.");
        }
        catch (Exception exception)
        {
            if (addedEntry is not null)
            {
                _simulationEntries.Remove(addedEntry.Session.Id);
                addedEntry.Session.Updated -= OnSimulationUpdated;
                addedEntry.Session.Logged -= OnSimulationLogged;
                await addedEntry.Session.DisposeAsync();
                RefreshSimulationRows();
            }
            ShowSimulationAddFeedback("Could not add session.", XRatioPalette.Danger);
            AddActivity($"Could not add simulation: {exception.Message}");
        }
    }

    private void ShowSimulationAddFeedback(string message, IBrush color)
    {
        _simulationAddFeedback.Text = UiText.TranslateMessage(message, _language);
        _simulationAddFeedback.Foreground = color;
    }

    private SimulationEntry AddSimulationEntry(SimulationOptions options, SimulationProgress? progress = null)
    {
        var session = new SimulationSession(options, progress: progress);
        var entry = new SimulationEntry(session, options);
        _simulationEntries.Add(session.Id, entry);
        session.Updated += OnSimulationUpdated;
        session.Logged += OnSimulationLogged;
        RefreshSimulationRows(session.Id);
        return entry;
    }

    private async Task LoadSimulationsAsync()
    {
        if (_simulationStore is null)
            return;
        var savedSessions = await _simulationStore.LoadAsync();
        var uniqueSessions = savedSessions.DistinctBy(saved => saved.WithoutProgress()).ToArray();
        foreach (var saved in uniqueSessions)
        {
            try
            {
                AddSimulationEntry(saved.ToOptions(), saved.Progress);
            }
            catch (Exception exception)
            {
                _unavailableSimulations.Add(saved);
                AddActivity($"Skipped saved simulation: {exception.Message}");
            }
        }
        _simulationsLoaded = true;
        if (uniqueSessions.Length != savedSessions.Count)
        {
            await _simulationStore.SaveAsync(uniqueSessions);
            AddActivity($"Removed {savedSessions.Count - uniqueSessions.Length} duplicate saved simulation(s).");
        }
        if (_simulationEntries.Count > 0)
            AddActivity($"Restored {_simulationEntries.Count} stopped simulation session(s).");
    }

    private Task PersistSimulationsAsync() => _simulationStore is null
        ? Task.CompletedTask
        : _simulationStore.SaveAsync(_simulationEntries.Values
            .Select(entry =>
            {
                var snapshot = entry.Session.Snapshot;
                return SavedSimulationSession.FromOptions(
                    entry.Options,
                    new SimulationProgress(snapshot.Uploaded, snapshot.Downloaded));
            })
            .Concat(_unavailableSimulations)
            .ToArray());

    /// <summary>
    /// Saves transfer totals when a session ends and at most once per interval
    /// while it runs, so a crash or restart does not lose the progress.
    /// </summary>
    private void SaveSimulationProgressWhenDue()
    {
        if (!_simulationsLoaded || _exiting)
            return;
        var ended = Interlocked.Exchange(ref _simulationEnded, 0) != 0;
        var now = DateTimeOffset.UtcNow;
        if (!ended && now < _nextSimulationSave)
            return;
        _nextSimulationSave = now + SimulationSaveInterval;
        _ = SaveSimulationProgressAsync();
    }

    private async Task SaveSimulationProgressAsync()
    {
        try
        {
            await PersistSimulationsAsync();
        }
        catch (Exception exception)
        {
            AddActivity($"Simulation settings persistence error: {exception.Message}");
        }
    }

    private async Task StartSelectedSimulationAsync()
    {
        if (GetSelectedSimulation() is not { } entry)
            return;
        try
        {
            await entry.Session.StartAsync();
        }
        catch (Exception exception)
        {
            AddActivity($"Simulation start failed: {exception.Message}");
        }
    }

    private async Task ToggleSelectedSimulationAsync()
    {
        if (GetSelectedSimulation() is not { } entry)
            return;

        if (ShouldShowStopAction(entry.Session.State))
            await StopSelectedSimulationAsync();
        else if (entry.Session.State is not SimulationState.Stopping)
            await StartSelectedSimulationAsync();
    }

    internal static bool ShouldShowStopAction(SimulationState state) =>
        state is SimulationState.Starting or SimulationState.Running;

    private async Task StopSelectedSimulationAsync()
    {
        if (GetSelectedSimulation() is not { } entry)
            return;
        try
        {
            await entry.Session.StopAsync();
        }
        catch (Exception exception)
        {
            AddActivity($"Simulation stop failed: {exception.Message}");
        }
    }

    private async Task UpdateSelectedSimulationAsync()
    {
        if (GetSelectedSimulation() is not { } entry)
            return;
        try
        {
            await entry.Session.UpdateNowAsync();
        }
        catch (Exception exception)
        {
            AddActivity($"Simulation update failed: {exception.Message}");
        }
    }

    private async Task RemoveSelectedSimulationAsync()
    {
        if (GetSelectedSimulationRow() is not { } row ||
            !_simulationEntries.TryGetValue(row.Id, out var entry))
        {
            AddActivity("Select a simulation session first.");
            return;
        }
        if (!await ConfirmDangerousActionAsync(
                "Remove simulation",
                $"Remove the stopped simulation “{entry.Options.Torrent.Name}”? This does not delete the .torrent file.",
                "Remove"))
            return;
        if (!_simulationEntries.Remove(row.Id, out entry))
            return;
        entry.Session.Updated -= OnSimulationUpdated;
        entry.Session.Logged -= OnSimulationLogged;
        RefreshSimulationRows();
        try
        {
            // Save first: the final tracker announce can take a while and must
            // not bring a removed session back if the application exits.
            await PersistSimulationsAsync();
            AddActivity($"Removed simulation: {entry.Options.Torrent.Name}.");
        }
        catch (Exception exception)
        {
            AddActivity($"Simulation settings persistence error: {exception.Message}");
        }
        finally
        {
            await entry.Session.DisposeAsync();
        }
    }

    private SimulationEntry? GetSelectedSimulation()
    {
        if (GetSelectedSimulationRow() is { } row && _simulationEntries.TryGetValue(row.Id, out var entry))
            return entry;
        AddActivity("Select a simulation session first.");
        return null;
    }

    private SimulationRow? GetSelectedSimulationRow() => _simulations.SelectedItem switch
    {
        SimulationRow row => row,
        ListBoxItem { Tag: SimulationRow row } => row,
        _ => null
    };

    private void OnSimulationUpdated(object? sender, SimulationSnapshot snapshot)
    {
        if (snapshot.State is SimulationState.Stopped or SimulationState.Faulted)
            Volatile.Write(ref _simulationEnded, 1);
        RequestSimulationRowsRefresh(snapshot.Id);
    }

    private void RequestSimulationRowsRefresh(Guid selectedId)
    {
        var schedule = false;
        lock (_simulationRefreshGate)
        {
            if (_exiting)
                return;

            // Several sessions publish on the same tick. Keep only the latest
            // selected id and rebuild the list once for the whole UI turn.
            _pendingSimulationRefreshId = selectedId;
            if (!_simulationRefreshScheduled)
            {
                _simulationRefreshScheduled = true;
                schedule = true;
            }
        }

        if (schedule)
            Dispatcher.UIThread.Post(DrainSimulationRowsRefresh, DispatcherPriority.Background);
    }

    private void DrainSimulationRowsRefresh()
    {
        Guid? selectedId;
        lock (_simulationRefreshGate)
        {
            selectedId = _pendingSimulationRefreshId;
            _pendingSimulationRefreshId = null;
            _simulationRefreshScheduled = false;
        }

        if (!_exiting && selectedId is not null)
        {
            if (_tabs.SelectedIndex == 2)
                UpdateLiveSimulationRows();
            else
                _simulationRowsRefreshPending = true;
            UpdateSimulationKpi();
            SaveSimulationProgressWhenDue();
        }

        var schedule = false;
        lock (_simulationRefreshGate)
        {
            if (!_exiting && _pendingSimulationRefreshId is not null && !_simulationRefreshScheduled)
            {
                _simulationRefreshScheduled = true;
                schedule = true;
            }
        }

        if (schedule)
            Dispatcher.UIThread.Post(DrainSimulationRowsRefresh, DispatcherPriority.Background);
    }

    private void OnSimulationLogged(object? sender, string message)
    {
        var name = sender is SimulationSession session ? session.Snapshot.Name : "Simulation";
        Dispatcher.UIThread.Post(() => AddActivity($"{name}: {message}"));
    }

    /// <summary>
    /// Applies live counters to the existing rows. Keeping the containers
    /// preserves the user's selection and scroll position, and only sessions
    /// whose snapshot changed are redrawn.
    /// </summary>
    private void UpdateLiveSimulationRows()
    {
        var items = _simulations.Items.OfType<ListBoxItem>().ToArray();
        if (items.Length != _simulationEntries.Count ||
            items.Any(item => item.Tag is not SimulationRow row || !_simulationEntries.ContainsKey(row.Id)))
        {
            RefreshSimulationRows();
            return;
        }

        var stateChanged = false;
        foreach (var item in items)
        {
            var previous = (SimulationRow)item.Tag!;
            var current = new SimulationRow(_simulationEntries[previous.Id].Session.Snapshot);
            if (current == previous)
                continue;

            stateChanged |= current.Snapshot.State != previous.Snapshot.State;
            var content = BuildSimulationContent(current);
            LocalizeTree(content);
            item.Tag = current;
            item.Content = content;
        }

        if (stateChanged)
            UpdateSimulationActionState();
    }

    private void RefreshSimulationRows(Guid? selectedId = null)
    {
        if (selectedId is null && GetSelectedSimulationRow() is { } selected)
            selectedId = selected.Id;
        _simulations.Items.Clear();
        foreach (var entry in _simulationEntries.Values.OrderBy(value => value.Options.Torrent.Name, StringComparer.OrdinalIgnoreCase))
        {
            var row = new SimulationRow(entry.Session.Snapshot);
            _simulations.Items.Add(BuildSimulationListItem(row));
        }
        _simulationsEmptyState.IsVisible = _simulationEntries.Count == 0;
        StyleButton(
            _simulationAddAction,
            _simulationEntries.Count == 0 ? ButtonTone.Primary : ButtonTone.Secondary,
            minWidth: 112);
        if (selectedId is { } id)
            _simulations.SelectedItem = _simulations.Items
                .OfType<ListBoxItem>()
                .FirstOrDefault(item => item.Tag is SimulationRow row && row.Id == id);
        if (_simulations.SelectedItem is ListBoxItem selectedItem)
            selectedItem.BringIntoView();
        UpdateSimulationActionState();
        UpdateOverviewMetrics();
        // Rows are rebuilt from snapshots, so apply the active language to the
        // newly-created controls as well as the static simulation surface.
        ApplyLocalization(_simulations);
    }

    private void UpdateSimulationActionState()
    {
        var entry = GetSelectedSimulationRow() is { } row &&
                    _simulationEntries.TryGetValue(row.Id, out var selected)
            ? selected
            : null;
        _simulationActions.IsEnabled = entry is not null;
        if (entry is null)
            return;

        var state = entry.Session.State;
        var showStop = ShouldShowStopAction(state);
        _simulationPrimaryAction.Content = L(showStop ? "■  Stop" : "▶  Start");
        StyleButton(
            _simulationPrimaryAction,
            showStop ? ButtonTone.DangerStrong : ButtonTone.Primary,
            minWidth: 112);
        _simulationPrimaryAction.IsEnabled = state is not SimulationState.Stopping;
        _simulationUpdateAction.IsEnabled = state == SimulationState.Running;
        _simulationRemoveAction.IsEnabled = state is not SimulationState.Starting and not SimulationState.Stopping;
        StyleButton(_simulationRemoveAction, ButtonTone.Danger, minWidth: 104);
    }

    private ListBoxItem BuildSimulationListItem(SimulationRow row) => new()
    {
        Tag = row,
        Content = BuildSimulationContent(row),
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Padding = new Thickness(0),
        MinHeight = 80
    };

    private Control BuildSimulationContent(SimulationRow row)
    {
        var snapshot = row.Snapshot;
        var accountName = string.IsNullOrWhiteSpace(snapshot.AccountName)
            ? null
            : snapshot.AccountName.Trim();
        var identity = new StackPanel
        {
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = snapshot.Name,
                    Foreground = XRatioPalette.Ink,
                    FontSize = 11.5,
                    FontWeight = FontWeight.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };
        var trackerIdentity = accountName is null
            ? snapshot.TrackerName
            : $"{accountName} · {snapshot.TrackerName}";
        identity.Children.Add(new TextBlock
        {
            Text = trackerIdentity,
            Foreground = XRatioPalette.Subtle,
            FontSize = 9.5,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        var total = snapshot.Downloaded + snapshot.Left;
        var ratio = double.IsPositiveInfinity(snapshot.Ratio)
            ? "∞"
            : snapshot.Ratio.ToString("0.000", CultureInfo.InvariantCulture);
        var next = snapshot.NextAnnounce?.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";
        var (statusKey, statusForeground, statusBackground) = snapshot.State switch
        {
            SimulationState.Running => ("●  Running", XRatioPalette.Positive, XRatioPalette.PositiveSoft),
            SimulationState.Starting => ("▶  Starting", XRatioPalette.Accent, XRatioPalette.AccentSoft),
            SimulationState.Stopping => ("■  Stopping", XRatioPalette.Danger, XRatioPalette.DangerSoft),
            SimulationState.Faulted => ("!  Error", XRatioPalette.Danger, XRatioPalette.DangerSoft),
            _ => ("■  Stopped", XRatioPalette.Muted, XRatioPalette.NeutralSoft)
        };
        var statusText = L(statusKey);
        var seeders = string.Format(
            CultureInfo.InvariantCulture,
            L("{0} seeders"),
            snapshot.Seeders);
        var leechers = string.Format(
            CultureInfo.InvariantCulture,
            L("{0} leechers"),
            snapshot.Leechers);
        var progress = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = snapshot.CompletionPercent,
            Height = 4,
            Background = XRatioPalette.Border,
            Foreground = snapshot.CompletionPercent >= 100 ? XRatioPalette.Positive : XRatioPalette.Accent,
            VerticalAlignment = VerticalAlignment.Center
        };
        var content = new StackPanel
        {
            Spacing = 3,
            Margin = new Thickness(4, 3),
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new Border
                        {
                            Background = statusBackground,
                            CornerRadius = new CornerRadius(4),
                            Padding = new Thickness(6, 2),
                            Child = new TextBlock
                            {
                                Text = statusText,
                                Foreground = statusForeground,
                                FontSize = 9,
                                FontWeight = FontWeight.SemiBold
                            }
                        },
                        Place(identity, column: 1)
                    }
                },
                new Border
                {
                    Background = XRatioPalette.MetricSurface,
                    BorderBrush = XRatioPalette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Child = new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("0.72*,1.25*,1.25*,1.18*,0.9*"),
                        Children =
                        {
                            BuildSimulationMetric("Ratio", ratio, null, divider: true),
                            Place(BuildSimulationMetric(
                                "Uploaded",
                                $"↑  {FormatBytes(snapshot.Uploaded)}",
                                $"{FormatBytes(snapshot.UploadRate)}/s",
                                divider: true), column: 1),
                            Place(BuildSimulationMetric(
                                "Downloaded",
                                $"↓  {FormatBytes(snapshot.Downloaded)}",
                                $"{FormatBytes(snapshot.DownloadRate)}/s",
                                divider: true), column: 2),
                            Place(BuildSimulationMetric(
                                "Peers",
                                 seeders,
                                 leechers,
                                divider: true), column: 3),
                            Place(BuildSimulationMetric("Next announce", next, null, divider: false), column: 4)
                        }
                    }
                },
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 2,
                            Children =
                            {
                                new TextBlock
                                {
                                     Text = string.Format(
                                         CultureInfo.InvariantCulture,
                                         L("Downloaded {0} of {1}"),
                                         FormatBytes(snapshot.Downloaded),
                                         FormatBytes(total)),
                                    Foreground = XRatioPalette.Subtle,
                                    FontSize = 8.5,
                                    FontFeatures = XRatioPalette.TabularNumbers
                                },
                                progress
                            }
                        },
                        Place(new TextBlock
                        {
                            Text = $"{snapshot.CompletionPercent:0.0}%",
                            Foreground = XRatioPalette.Ink,
                            FontSize = 9.5,
                            FontWeight = FontWeight.SemiBold,
                            FontFeatures = XRatioPalette.TabularNumbers,
                            VerticalAlignment = VerticalAlignment.Bottom
                        }, column: 1)
                    }
                }
            }
        };
        return content;
    }

    private static Border BuildSimulationMetric(
        string label,
        string value,
        string? detail,
        bool divider)
    {
        var stack = new StackPanel
        {
            Spacing = 0,
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    Foreground = XRatioPalette.Subtle,
                    FontSize = 7.5,
                    FontWeight = FontWeight.Medium
                },
                new TextBlock
                {
                    Text = detail is null ? value : $"{value}  ·  {detail}",
                    Foreground = XRatioPalette.Ink,
                    FontSize = 9.5,
                    FontWeight = FontWeight.SemiBold,
                    FontFeatures = XRatioPalette.TabularNumbers,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };
        return new Border
        {
            BorderBrush = XRatioPalette.Border,
            BorderThickness = divider ? new Thickness(0, 0, 1, 0) : new Thickness(0),
            Padding = new Thickness(6, 2),
            MinHeight = 30,
            Child = stack
        };
    }

    private async Task StopAllSimulationsAsync()
    {
        // Stop in parallel: one unreachable tracker takes up to a minute to
        // time out, and those delays would otherwise add up on exit.
        await Task.WhenAll(_simulationEntries.Values.Select(entry =>
        {
            entry.Session.Updated -= OnSimulationUpdated;
            entry.Session.Logged -= OnSimulationLogged;
            return entry.Session.DisposeAsync().AsTask();
        }));
    }

    private static long ParseKiBPerSecond(TextBox input, string name)
    {
        var value = ParseDouble(input, name);
        if (value < 0 || value > SimulationOptions.MaximumTransferRateBytesPerSecond / 1024d)
            throw new ArgumentOutOfRangeException(name, "Rate is outside the supported range.");
        return checked((long)Math.Round(value * 1024));
    }

    private static Border BuildCompactGroup(
        string title,
        Control body,
        bool showTitle = true) =>
        new()
        {
            Background = XRatioPalette.SurfaceRaised,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 9),
            Child = showTitle
                ? new Grid
                {
                    RowDefinitions = new RowDefinitions("Auto,*"),
                    RowSpacing = 9,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = title,
                            FontSize = 11,
                            FontWeight = FontWeight.Bold,
                            Foreground = XRatioPalette.Ink
                        },
                        Place(body, row: 1)
                    }
                }
                : body
        };

    private static Grid BuildCompactFieldRow(string label, Control editor) =>
        new()
        {
            ColumnDefinitions = new ColumnDefinitions("90,*"),
            ColumnSpacing = 8,
            Children =
            {
                CreateCompactLabel(label),
                Place(editor, column: 1)
            }
        };

    private Grid BuildTorrentIdentityRow() =>
        new()
        {
            ColumnDefinitions = new ColumnDefinitions("90,*,36,120"),
            ColumnSpacing = 8,
            Children =
            {
                CreateCompactLabel("Hash"),
                Place(_simulationInfoHash, column: 1),
                Place(CreateCompactLabel("Size"), column: 2),
                Place(_simulationInfoSize, column: 3)
            }
        };

    private Control BuildSimulationOptionsGrid()
    {
        _simulationAnnounceInterval.Width = 88;
        _simulationAnnounceInterval.MinWidth = 88;
        _simulationCompleted.Width = 72;
        _simulationCompleted.MinWidth = 72;
        _simulationStopValue.Width = 96;
        _simulationStopValue.MinWidth = 96;
        _simulationStopHint.FontSize = 10.5;
        _simulationStopHint.Foreground = XRatioPalette.Muted;
        _simulationStopHint.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _simulationStopHint.Margin = new Thickness(0, 1, 0, 0);
        var primary = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,88,24,Auto,220,24,Auto,72,*"),
            ColumnSpacing = 8,
            Children =
            {
                CreateCompactLabel("Update interval (s)"),
                Place(_simulationAnnounceInterval, column: 1),
                Place(CreateCompactLabel("Client"), column: 3),
                Place(_simulationClient, column: 4),
                Place(CreateCompactLabel("Finished (%)"), column: 6),
                Place(_simulationCompleted, column: 7)
            }
        };
        _simulationStopValueEditor.ColumnDefinitions = new ColumnDefinitions("Auto,Auto");
        _simulationStopValueEditor.ColumnSpacing = 6;
        _simulationStopValueEditor.HorizontalAlignment = HorizontalAlignment.Left;
        _simulationStopValueEditor.VerticalAlignment = VerticalAlignment.Center;
        _simulationStopValueEditor.Children.Clear();
        _simulationStopValueEditor.Children.Add(_simulationStopValue);
        _simulationStopValueEditor.Children.Add(Place(_simulationTimerUnitSelector, column: 1));
        var stop = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,180,Auto,*"),
            ColumnSpacing = 8,
            Children =
            {
                CreateCompactLabel("Stop"),
                Place(_simulationStopMode, column: 1),
                Place(_simulationStopValueEditor, column: 2)
            }
        };
        return new StackPanel { Spacing = 6, Children = { primary, stop, _simulationStopHint } };
    }

    private void UpdateSimulationStopEditor()
    {
        var mode = Math.Clamp(_simulationStopMode.SelectedIndex, 0, 4);
        var (placeholder, hint) = mode switch
        {
            SimulationTimerStopMode => ("Duration", "Timer starts when Start is pressed and stops this session after the selected duration."),
            2 => ("MiB", "Stop automatically after this session uploads the selected amount."),
            3 => ("MiB", "Stop automatically after this session downloads the selected amount."),
            4 => ("Ratio", "Stop automatically when the selected upload/download ratio is reached."),
            _ => ("Not used", "Leave Never selected for manual stopping, or choose a rule above to stop automatically.")
        };

        _simulationStopValueEditor.IsVisible = mode > 0;
        _simulationStopValue.IsEnabled = mode > 0;
        _simulationTimerUnitSelector.IsVisible = mode == SimulationTimerStopMode;
        _simulationTimerUnitSelector.IsEnabled = mode == SimulationTimerStopMode;
        _simulationStopValue.PlaceholderText = L(placeholder);
        _simulationStopHint.Text = L(hint);
    }

    private Border BuildSimulationTimerUnitSelector()
    {
        ConfigureSimulationTimerUnitToggle(_simulationTimerMinutes, SimulationTimerMinutes, "SimulationTimerMinutes");
        ConfigureSimulationTimerUnitToggle(_simulationTimerHours, SimulationTimerHours, "SimulationTimerHours");
        _simulationTimerUnitSelector.Tag = "SimulationTimerUnitSelector";
        _simulationTimerUnitSelector.Width = SimulationTimerUnitSelectorWidth;
        _simulationTimerUnitSelector.MinWidth = SimulationTimerUnitSelectorWidth;
        _simulationTimerUnitSelector.MinHeight = 32;
        _simulationTimerUnitSelector.Height = 32;
        _simulationTimerUnitSelector.Padding = new Thickness(2);
        _simulationTimerUnitSelector.Background = XRatioPalette.SurfaceRaised;
        _simulationTimerUnitSelector.BorderBrush = XRatioPalette.Border;
        _simulationTimerUnitSelector.BorderThickness = new Thickness(1);
        _simulationTimerUnitSelector.CornerRadius = new CornerRadius(7);
        _simulationTimerUnitSelector.VerticalAlignment = VerticalAlignment.Center;
        _simulationTimerUnitSelector.Child = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 2,
            Children =
            {
                _simulationTimerMinutes,
                Place(_simulationTimerHours, column: 1)
            }
        };
        _simulationTimerMinutes.Click += (_, _) => SetSimulationTimerUnit(SimulationTimerMinutes);
        _simulationTimerHours.Click += (_, _) => SetSimulationTimerUnit(SimulationTimerHours);
        SetSimulationTimerUnit(SimulationTimerMinutes, persist: false);
        return _simulationTimerUnitSelector;
    }

    private static void ConfigureSimulationTimerUnitToggle(
        ToggleButton button,
        string label,
        string tag)
    {
        button.Tag = tag;
        button.Content = label;
        button.Width = 50;
        button.MinWidth = 50;
        button.MinHeight = 26;
        button.Height = 26;
        button.Padding = new Thickness(5, 2);
        button.Background = Brushes.Transparent;
        button.BorderBrush = Brushes.Transparent;
        button.BorderThickness = new Thickness(0);
        button.CornerRadius = new CornerRadius(5);
        button.Foreground = XRatioPalette.Muted;
        button.FontSize = 10.5;
        button.FontWeight = FontWeight.SemiBold;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        button.Cursor = new Cursor(StandardCursorType.Hand);
        AutomationProperties.SetName(button, label);
    }

    private void SetSimulationTimerUnit(string? unit, bool persist = true)
    {
        _simulationTimerUnit = NormalizeSimulationTimerUnit(unit);
        var minutesSelected = _simulationTimerUnit == SimulationTimerMinutes;
        _simulationTimerMinutes.IsChecked = minutesSelected;
        _simulationTimerHours.IsChecked = !minutesSelected;
        ApplySimulationTimerUnitVisual(_simulationTimerMinutes, minutesSelected);
        ApplySimulationTimerUnitVisual(_simulationTimerHours, !minutesSelected);
        if (persist)
            QueueSimulationFormPersistence();
    }

    private static void ApplySimulationTimerUnitVisual(ToggleButton button, bool selected)
    {
        button.Background = selected ? XRatioPalette.AccentSoft : Brushes.Transparent;
        button.BorderBrush = selected ? XRatioPalette.Accent : Brushes.Transparent;
        button.BorderThickness = selected ? new Thickness(1) : new Thickness(0);
        button.Foreground = selected ? XRatioPalette.Accent : XRatioPalette.Muted;
    }

    private static TextBlock CreateCompactLabel(string text) =>
        new()
        {
            Text = text,
            FontSize = 12,
            Foreground = XRatioPalette.Ink,
            VerticalAlignment = VerticalAlignment.Center
        };

    private static Grid BuildSimulationSpeedRow(
        string label,
        TextBox baseline,
        CheckBox randomEnabled,
        TextBox minimum,
        TextBox maximum)
    {
        AutomationProperties.SetName(baseline, label);
        AutomationProperties.SetName(minimum, label + " — Min");
        AutomationProperties.SetName(maximum, label + " — Max");
        AutomationProperties.SetName(randomEnabled, label + " — + Random values");
        baseline.Width = 96;
        baseline.MinWidth = 96;
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("150,96,144,Auto,64,Auto,64,*"),
            ColumnSpacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    Foreground = XRatioPalette.Ink,
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center
                },
                Place(baseline, column: 1),
                Place(randomEnabled, column: 2),
                Place(new TextBlock
                {
                    Text = "Min",
                    Foreground = XRatioPalette.Muted,
                    VerticalAlignment = VerticalAlignment.Center
                }, column: 3),
                Place(minimum, column: 4),
                Place(new TextBlock
                {
                    Text = "Max",
                    Foreground = XRatioPalette.Muted,
                    VerticalAlignment = VerticalAlignment.Center
                }, column: 5),
                Place(maximum, column: 6)
            }
        };
    }

    private static ScrollViewer BuildVerticalSimulationScroller(Control content) =>
        new()
        {
            Content = content,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };

    private static void ConfigureCompactSimulationControls(params Control[] controls)
    {
        foreach (var control in controls)
        {
            control.MinHeight = 32;
            if (control is TextBox textBox)
                textBox.Padding = new Thickness(8, 4);
        }
    }
}
