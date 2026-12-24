using System.Collections.Concurrent;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;
using XRatio.Core.Platform;
using XRatio.Core.Simulation;
using XRatio.Core.Torrents;
using XRatio.Proxy;

namespace XRatio.Desktop;

/*
 * IMPECCABLE DIRECTION · seed 17816432 · assigned direction 4
 * THESIS: XRatio is a local ratio control plane; the first viewport reads like an instrument, not a card dashboard.
 * OWN-WORLD: spectral observation console — ruled surfaces, restrained cyan/green signals, compact humanist UI type, and data-only tabular numerals.
 * STORY: confirm the local proxy channel, distinguish interception from simulation, then move directly to the relevant control surface.
 * FIRST VIEWPORT: a two-column runtime readout with one large proxy channel, operating modes, explicit failure recovery, and a quiet trust note.
 * FORM: operate / observation console, assigned direction 4, concept seed 17816432.
 * FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance.
 */
public sealed partial class MainWindow : Window
{
    private const string RepositoryUrl = "https://github.com/Mac-Cipher/XRatio";
    private const string BugReportUrl = "https://github.com/Mac-Cipher/XRatio/issues/new";
    private const int SimulationTimerStopMode = 1;
    private const string SimulationTimerMinutes = "Minutes";
    private const string SimulationTimerHours = "Hours";
    private const double SimulationTimerUnitSelectorWidth = 108;
    private const double CloseButtonSize = 36;
    private const double CloseGlyphSize = 16;
    private const double SimulationSessionsHeaderHeight = 42;
    private const double SimulationSessionsSurfaceHeight = 176;
    private const double UpdateIndicatorCollapsedWidth = 36;
    private const double UpdateIndicatorMinExpandedWidth = 88;
    private const double UpdateIndicatorMaxExpandedWidth = 128;
    private const double UpdateIndicatorTransitionMilliseconds = 170;
    private const int ProxyActivityBatchSize = 128;
    private static readonly TimeSpan ExitStepTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan SimulationSaveInterval = TimeSpan.FromMinutes(1);
    private static readonly string[] ByteSuffixes = ["B", "KB", "MB", "GB", "TB"];

    private readonly ISettingsStore _store;
    private readonly IAutostartService _autostart;
    private readonly ICertificateAuthorityService _certificates;
    private readonly IProxyDebugLogger? _debugLogger;
    private readonly SimulationSessionStore? _simulationStore;
    private readonly Action _shutdown;
    private readonly AnnounceTransformer _transformer = new();
    private readonly SemaphoreSlim _settingsSaveGate = new(1, 1);
    private readonly SemaphoreSlim _proxyLifecycleGate = new(1, 1);
    private readonly ListBox _activity = new();
    private readonly TabControl _tabs = new();
    private readonly ContentPresenter _tabContentHost = new();
    private readonly List<(Button Button, Border Row)> _navigationItems = [];
    private readonly ListBox _torrents = new();
    private readonly TorrentNameCatalog _torrentNames = new();
    private readonly ListBox _simulations = new();
    private readonly StackPanel _torrentsEmptyState = new();
    private readonly StackPanel _simulationsEmptyState = new();
    private readonly Grid _simulationActions = new();
    private readonly Button _simulationPrimaryAction = new();
    private readonly Button _simulationUpdateAction = new();
    private readonly Button _simulationRemoveAction = new();
    private readonly Button _simulationAddAction = new();
    private readonly TextBlock _simulationAddFeedback = new();
    private readonly TextBlock _status = new();
    private readonly Border _statusIndicator = new();
    private readonly Border _overviewProxyIndicator = new();
    private readonly Border _startupFailureBanner = new();
    private readonly Border _httpsBlockedBanner = new();
    private readonly TextBlock _httpsBlockedTitle = new();
    private readonly TextBlock _httpsBlockedDetail = new();
    private readonly TextBlock _startupFailureTitle = new();
    private readonly TextBlock _startupFailureDetail = new();
    private readonly Button _toggle = new();
    private readonly Button _pause = new();
    private readonly Button _hide = new();
    private readonly TextBox _port = new();
    private readonly TextBox _minimumPeers = new();
    private readonly TextBox _downloadRatioMin = new();
    private readonly TextBox _downloadRatioMax = new();
    private readonly TextBox _uploadRatioMin = new();
    private readonly TextBox _uploadRatioMax = new();
    private readonly TextBox _boost = new();
    private readonly TextBox _boostChance = new();
    private readonly CheckBox _onlyTrackers = new();
    private readonly CheckBox _onlyLocal = new();
    private readonly CheckBox _proxyDebugLogging = new();
    private readonly CheckBox _noDownload = new();
    private readonly CheckBox _pretendSeed = new();
    private readonly CheckBox _autoStart = new();
    private readonly CheckBox _startMinimized = new();
    private readonly CheckBox _showTrayIcon = new();
    private readonly CheckBox _certificateConsent = new();
    private readonly TextBlock _certificateStatus = new();
    private readonly TextBlock _certificateStatusDetail = new();
    private readonly TextBlock _autostartCapability = new();
    private readonly TextBlock _certificateCapability = new();
    private readonly ScrollViewer _settingsScroller = new();
    private readonly ScrollViewer _platformScroller = new();
    private readonly ScrollViewer _overviewScroller = new();
    private readonly Button _trustCertificate = new();
    private readonly Button _removeCertificate = new();
    private readonly Button _settingsResetAction = new();
    private readonly Button _settingsSaveAction = new();
    private readonly TextBlock _settingsSaveStatus = new();
    private readonly Button _checkUpdates = new();
    private readonly Button _downloadUpdate = new();
    private readonly Button _updateIndicator = new();
    private readonly Button _bugReportButton = new();
    private readonly PathIcon _updateIndicatorIcon = new();
    private readonly TextBlock _updateIndicatorLabel = new();
    private bool _updateIndicatorPointerOver;
    private bool _updateIndicatorFocused;
    private readonly CheckBox _checkUpdatesOnStartup = new();
    private readonly TextBlock _updateStatus = new();
    private readonly Border _onboardingOverlay = new();
    private readonly TextBlock _onboardingTitle = new();
    private readonly TextBlock _onboardingIntro = new();
    private readonly TextBlock _onboardingStepCounter = new();
    private readonly TextBlock _onboardingStepStatusIcon = new();
    private readonly TextBlock _onboardingStepStatus = new();
    private readonly TextBlock _onboardingStepTitle = new();
    private readonly TextBlock _onboardingStepDescription = new();
    private readonly TextBlock _onboardingStepDetail = new();
    private readonly StackPanel _onboardingDots = new();
    private readonly Button _onboardingAction = new();
    private readonly Button _onboardingMarkDone = new();
    private readonly Button _onboardingPrevious = new();
    private readonly Button _onboardingNext = new();
    private readonly Button _onboardingClose = new();
    private readonly Button _restoreOnboarding = new();
    private readonly TextBlock _onboardingSettingsStatus = new();
    private readonly TextBlock _onboardingChecklistProgress = new();
    private readonly StackPanel _onboardingChecklistContainer = new();
    private readonly StackPanel _onboardingNavigationGroup = new();
    private readonly Button _onboardingSidebarClose = new();
    private readonly TextBlock _onboardingSidebarCounter = new();
    private readonly TextBlock _onboardingSidebarStatusIcon = new();
    private readonly TextBlock _onboardingSidebarTitle = new();
    private readonly TextBlock _onboardingSidebarDescription = new();
    private readonly TextBlock _onboardingSidebarDetail = new();
    private readonly StackPanel _onboardingSidebarDots = new();
    private readonly Button _onboardingSidebarAction = new();
    private readonly Button _onboardingSidebarDone = new();
    private readonly Button _onboardingSidebarPrevious = new();
    private readonly Button _onboardingSidebarNext = new();
    private readonly List<OnboardingSidebarRowView> _onboardingSidebarRows = [];
    private readonly ComboBox _themeMode = new();
    private readonly ComboBox _accentColor = new();
    private readonly ComboBox _trayIconStyle = new();
    private readonly ComboBox _languageMode = new();
    private readonly TextBlock _overviewProxyKpi = new();
    private readonly TextBlock _overviewTorrentKpi = new();
    private readonly TextBlock _overviewSimulationKpi = new();
    private readonly TextBlock _overviewReportedKpi = new();
    private readonly TextBlock _overviewOnboardingCounter = new();
    private readonly TextBlock _overviewOnboardingProgress = new();
    private readonly TextBlock _overviewOnboardingStatusIcon = new();
    private readonly TextBlock _overviewOnboardingTitle = new();
    private readonly TextBlock _overviewOnboardingDescription = new();
    private readonly TextBlock _overviewOnboardingDetail = new();
    private readonly StackPanel _overviewOnboardingDots = new();
    private readonly Button _overviewOnboardingAction = new();
    private readonly Button _overviewOnboardingDone = new();
    private readonly Button _overviewOnboardingPrevious = new();
    private readonly Button _overviewOnboardingNext = new();
    private readonly Button _overviewOnboardingClose = new();
    private readonly Border _overviewOnboardingCard = new();
    private readonly Border _interceptionOnboardingCoachmark = new();
    private readonly TextBlock _interceptionCoachmarkTitle = new();
    private readonly TextBlock _interceptionCoachmarkSteps = new();
    private readonly TextBlock _interceptionCoachmarkTroubleshooting = new();
    private readonly Button _interceptionCoachmarkClose = new();
    private readonly Button _interceptionCoachmarkDone = new();
    private readonly Border _simulationOnboardingCoachmark = new();
    private readonly TextBlock _simulationCoachmarkTitle = new();
    private readonly TextBlock _simulationCoachmarkSteps = new();
    private readonly TextBlock _simulationCoachmarkTroubleshooting = new();
    private readonly Button _simulationCoachmarkClose = new();
    private readonly Button _simulationCoachmarkDone = new();
    private readonly Border _overviewTorrentClientScreenshot = new();
    private readonly TextBlock _overviewTorrentClientScreenshotTitle = new();
    private readonly Border _overviewOtherTorrentClientsHint = new();
    private readonly TextBlock _overviewOtherTorrentClientsTitle = new();
    private readonly TextBlock _overviewOtherTorrentClientsDescription = new();
    private readonly TextBox _torrentPath = new();
    private readonly CheckBox _simulationRevealPrivateValues = new();
    private readonly TextBox _simulationAccountName = new();
    private readonly ComboBox _simulationTracker = new();
    private readonly ComboBox _simulationClient = new();
    private readonly ComboBox _simulationStopMode = new();
    private readonly Grid _simulationStopValueEditor = new();
    private readonly ToggleButton _simulationTimerMinutes = new();
    private readonly ToggleButton _simulationTimerHours = new();
    private readonly Border _simulationTimerUnitSelector = new();
    private readonly TextBlock _simulationStopHint = new();
    private readonly TextBox _simulationInfoHash = new();
    private readonly TextBox _simulationInfoSize = new();
    private readonly TextBox _simulationUploadRate = new();
    private readonly TextBox _simulationDownloadRate = new();
    private readonly TextBox _simulationCompleted = new();
    private readonly CheckBox _simulationRandomUpload = new();
    private readonly TextBox _simulationRandomUploadMin = new();
    private readonly TextBox _simulationRandomUploadMax = new();
    private readonly CheckBox _simulationRandomDownload = new();
    private readonly TextBox _simulationRandomDownloadMin = new();
    private readonly TextBox _simulationRandomDownloadMax = new();
    private readonly TextBox _simulationPort = new();
    private readonly TextBox _simulationNumWant = new();
    private readonly TextBox _simulationAnnounceInterval = new();
    private readonly TextBox _simulationStopValue = new();
    private readonly TextBox _simulationProxyAddress = new();
    private readonly TextBox _simulationProxyUsername = new();
    private readonly Dictionary<Guid, SimulationEntry> _simulationEntries = [];
    // Saved sessions whose .torrent file could not be opened this time (moved
    // file, unplugged drive). They are kept so the next save does not drop them.
    private readonly List<SavedSimulationSession> _unavailableSimulations = [];
    private readonly ConcurrentQueue<ProxyEvent> _pendingProxyActivities = new();
    private readonly object _simulationRefreshGate = new();
    private readonly SemaphoreSlim _updateCheckGate = new(1, 1);
    private readonly DispatcherTimer _updateTimer = new() { Interval = UpdateRetryInterval };
    private DateTimeOffset? _lastUpdateCheck;
    private TorrentMetadata? _pendingTorrent;
    private XRatioSettings _settings = new();
    private string _language = UiText.English;
    private string _statusCanonicalText = "Loading configuration…";
    private HttpProxyServer? _proxy;
    private bool _exiting;
    private bool _exitStarted;
    private bool _simulationsLoaded;
    private int _simulationEnded;
    private DateTimeOffset _nextSimulationSave;
    private string? _blockedHttpsHost;
    private bool _torrentNamesRefreshing;
    private bool _paused;
    private bool _sessionPersisted;
    private bool _startupInitializationStarted;
    private bool _settingsLoaded;
    private bool _restoringSimulationForm;
    private string _simulationTimerUnit = SimulationTimerMinutes;
    private bool _simulationCompletedCustomized;
    private bool _suppressSettingsDirty;
    private bool _settingsDirty;
    private bool _settingsResetInProgress;
    private bool _restoreRequested;
    private bool _startupCompleted;
    private bool _trayProbed;
    // Always present on Windows; reported by LinuxTrayMonitor on Linux.
    private bool _trayAvailable = OperatingSystem.IsWindows();
    private bool _suppressLanguageSelection;
    private bool _ratioShapingWarningAcknowledged;
    private bool _ratioShapingWarningShowing;
    private Uri? _latestReleaseUri;
    private Uri? _latestDownloadUri;
    private UpdateCheckResult? _latestUpdate;
    private bool _updateInstallInProgress;
    private bool _onboardingBuilt;
    private bool _onboardingAutoDismissPending;
    private bool _onboardingReplayActive;
    private bool _certificateTrusted;
    private bool _torrentClientDetectionComplete;
    private DetectedTorrentClient? _detectedTorrentClient;
    private int _onboardingStepIndex;
    private int _torrentPersistenceRequested;
    private int _torrentPersistenceWriterRunning;
    private int _proxyActivityDrainScheduled;
    private bool _simulationRefreshScheduled;
    private bool _simulationRowsRefreshPending;
    private bool _torrentsRefreshPending;
    private Guid? _pendingSimulationRefreshId;
    private CancellationTokenSource? _simulationFormSaveCancellation;
    private double _simulationSessionsHeight = SimulationSessionsSurfaceHeight;
    private bool _isDraggingSimulationSessions;
    private DateTimeOffset _sessionStarted;

    internal static readonly IReadOnlyList<string> TrayIconStyles = ["Color", "Monochrome"];

    private static class OnboardingStepIds
    {
        public const string Qbittorrent = "qbittorrent";
        public const string Https = "https";
        public const string Interception = "interception";
        public const string Simulation = "simulation";
    }

    private enum OnboardingAction
    {
        OpenGuide,
        OpenPlatform,
        OpenInterception,
        OpenSimulation
    }

    private sealed class OnboardingSidebarRowView
    {
        public OnboardingSidebarRowView(
            int stepIndex,
            Button button,
            Border statusBadge,
            TextBlock status,
            TextBlock title,
            TextBlock meta,
            Border metaPill,
            TextBlock chevron)
        {
            StepIndex = stepIndex;
            Button = button;
            StatusBadge = statusBadge;
            Status = status;
            Title = title;
            Meta = meta;
            MetaPill = metaPill;
            Chevron = chevron;
        }

        public int StepIndex { get; }
        public Button Button { get; }
        public Border StatusBadge { get; }
        public TextBlock Status { get; }
        public TextBlock Title { get; }
        public TextBlock Meta { get; }
        public Border MetaPill { get; }
        public TextBlock Chevron { get; }
    }

    private sealed record OnboardingStep(
        string Id,
        string Title,
        string Description,
        string Detail,
        string ActionLabel,
        OnboardingAction Action,
        bool Optional = false);

    private static readonly IReadOnlyList<OnboardingStep> OnboardingSteps =
    [
        new(
            OnboardingStepIds.Qbittorrent,
            "Connect your torrent client",
            "Configure qBittorrent or another torrent client to use XRatio as its HTTP proxy.",
            "Host 127.0.0.1 · use the XRatio port",
            "Open setup guide",
            OnboardingAction.OpenGuide),
        new(
            OnboardingStepIds.Https,
            "Enable HTTPS when needed",
            "Optional: trust the local CA for HTTPS trackers.",
            "Platform > HTTPS interception",
            "Open Platform",
            OnboardingAction.OpenPlatform,
            Optional: true),
        new(
            OnboardingStepIds.Interception,
            "Use interception",
            "Open the live tracker view and learn what appears there.",
            "Torrent · tracker · peers · counters · last announce",
            "Show me how",
            OnboardingAction.OpenInterception),
        new(
            OnboardingStepIds.Simulation,
            "Use simulation",
            "Create and run an independent tracker session from a .torrent file.",
            "Choose file · add session · start · monitor",
            "Show me how",
            OnboardingAction.OpenSimulation)
    ];

    public MainWindow(
        ISettingsStore store,
        IAutostartService autostart,
        ICertificateAuthorityService certificates,
        Action shutdown,
        IProxyDebugLogger? debugLogger = null,
        SimulationSessionStore? simulationStore = null)
    {
        _store = store;
        _autostart = autostart;
        _certificates = certificates;
        _debugLogger = debugLogger;
        _simulationStore = simulationStore;
        _shutdown = shutdown;
        Title = ResolveWindowTitle(OperatingSystem.IsWindows());
        Width = 1280;
        Height = 800;
        MinWidth = 800;
        MinHeight = 640;
        Background = XRatioPalette.Canvas;
        FontFamily = DesktopTypography.TextFamily;
        Icon = App.CreateAppIcon();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = BuildContent();
        AddHandler(
            InputElement.PointerPressedEvent,
            OnWindowPointerPressed,
            RoutingStrategies.Tunnel);
        Closing += OnClosing;
        Opened += OnOpened;
    }

    internal static string ResolveWindowTitle(bool isWindows) => "XRatio";

    internal static string NormalizeThemeMode(string? themeMode) =>
        ThemePalette.Normalize(themeMode);

    internal static string NormalizeAccentColor(string? accentColor) =>
        AccentPalette.Normalize(accentColor);

    internal static string NormalizeSimulationTimerUnit(string? unit) =>
        string.Equals(unit?.Trim(), SimulationTimerHours, StringComparison.OrdinalIgnoreCase)
            ? SimulationTimerHours
            : SimulationTimerMinutes;

    internal static string NormalizeTrayIconStyle(string? trayIconStyle) =>
        string.Equals(trayIconStyle?.Trim(), "Monochrome", StringComparison.OrdinalIgnoreCase)
            ? "Monochrome"
            : "Color";

    internal const string ExistingSimulationFeedback =
        "Already added — the existing session is selected.";

    internal static double ResolveSimulationTabsMaxHeight(double windowHeight) =>
        Math.Max(280, windowHeight - 308);

    internal bool IsProxyRunning => _proxy?.IsRunning == true;

    internal bool IsProxyPaused => _paused;

    internal bool IsUpdateAvailable => _latestUpdate?.IsUpdateAvailable == true;

    internal bool WantsTrayIcon => _settings.ShowTrayIcon;

    internal bool IsTrayIconEnabled => IsTrayAvailable() && WantsTrayIcon;

    internal bool UseMonochromeTrayIcon =>
        string.Equals(_settings.TrayIconStyle, "Monochrome", StringComparison.Ordinal);

    internal string CurrentLanguage => _language;

    internal event Action<bool, bool>? RuntimeStateChanged;

    internal event Action<bool>? UpdateAvailabilityChanged;

    internal event Action<string>? LanguageChanged;

    private void OnWindowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!ShouldClearFocusForPointer(e.Source as Visual, this))
            return;

        FocusManager?.Focus(null, NavigationMethod.Pointer, e.KeyModifiers);
    }

    internal static bool ShouldClearFocusForPointer(Visual? source, Visual root)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            if (ReferenceEquals(current, root))
                return true;

            if (current is IInputElement input &&
                input.Focusable &&
                input.IsEnabled &&
                input.IsHitTestVisible &&
                IsInteractiveFocusControl(current))
                return false;
        }

        return false;
    }

    private static bool IsInteractiveFocusControl(Visual visual) =>
        visual is TextBox or
            ComboBox or
            ComboBoxItem or
            CheckBox or
            ToggleButton or
            Button or
            ListBoxItem or
            TabItem or
            MenuItem;

    internal static bool ShouldStartMinimized(
        bool trayAvailable,
        bool startMinimizedSetting,
        bool minimizedCommandLine) =>
        trayAvailable && (startMinimizedSetting || minimizedCommandLine);

    internal static bool ShouldHideAfterStartup(
        bool trayAvailable,
        bool startMinimizedSetting,
        bool minimizedCommandLine,
        bool restoreRequested) =>
        !restoreRequested && ShouldStartMinimized(
            trayAvailable,
            startMinimizedSetting,
            minimizedCommandLine);

    internal static bool ShouldHideOnWindowClose(bool trayAvailable) => trayAvailable;

    internal static string MaskLocalPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;
        var fileName = Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(fileName) ? "Selected torrent" : $"…{Path.DirectorySeparatorChar}{fileName}";
    }

    internal static string MaskTrackerUrl(string? tracker)
    {
        if (!Uri.TryCreate(tracker, UriKind.Absolute, out var uri))
            return tracker ?? string.Empty;
        var builder = new UriBuilder(uri)
        {
            UserName = string.Empty,
            Password = string.Empty,
            Query = string.Empty,
            Fragment = string.Empty
        };
        // Trackers place the passkey before or after "announce", so check
        // every segment rather than only the last one.
        var segments = builder.Path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(LooksSensitive))
            builder.Path = "/" + string.Join(
                '/',
                segments.Select(segment => LooksSensitive(segment) ? "••••••••" : segment));
        return builder.Uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.Unescaped);
    }

    internal static string DescribeStartupFailure(Exception exception, int port)
    {
        var socket = FindSocketException(exception);
        return socket?.SocketErrorCode == SocketError.AddressAlreadyInUse ||
               exception.Message.Contains("socket", StringComparison.OrdinalIgnoreCase) ||
               exception.Message.Contains("address", StringComparison.OrdinalIgnoreCase)
            ? $"Port {port} is already in use. Interception is stopped until you choose a free port or close the other listener."
            : $"Interception is stopped. {exception.Message}";
    }

    private static bool LooksSensitive(string value) =>
        value.Length >= 16 && value.All(character =>
            char.IsLetterOrDigit(character) || character is '-' or '_' or '.' or '~' or '%');

    private static SocketException? FindSocketException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is SocketException socket)
                return socket;
            exception = exception.InnerException;
        }
        return null;
    }

    private Control BuildContent()
    {
        SetStatus("Loading configuration…");
        _status.Foreground = XRatioPalette.Muted;
        _status.FontSize = 12;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.MaxWidth = 250;
        _status.VerticalAlignment = VerticalAlignment.Center;
        StyleButton(_toggle, ButtonTone.Primary, minWidth: 72);
        _toggle.Content = "Start";
        _toggle.Click += async (_, _) => await ToggleProxyAsync();
        StyleButton(_pause, ButtonTone.Secondary, minWidth: 72);
        _pause.Content = "Pause";
        _pause.IsEnabled = false;
        _pause.Click += (_, _) => TogglePause();
        _settingsSaveAction.Content = "Save changes";
        StyleButton(_settingsSaveAction, ButtonTone.Primary, minWidth: 112);
        _settingsSaveAction.IsEnabled = false;
        _settingsSaveAction.Click += async (_, _) => await SaveAndApplyAsync();
        _settingsResetAction.Content = "Reset to defaults";
        _settingsResetAction.Tag = "ResetSettings";
        StyleButton(_settingsResetAction, ButtonTone.Danger, minWidth: 148);
        _settingsResetAction.IsEnabled = false;
        _settingsResetAction.Click += async (_, _) => await ResetSettingsAsync();
        StyleButton(_hide, ButtonTone.Quiet, minWidth: 72);
        _hide.Content = "To tray";
        _hide.IsVisible = ShouldHideOnWindowClose(IsTrayAvailable());
        _hide.Click += (_, _) => Hide();

        _tabs.Background = Brushes.Transparent;
        _tabs.BorderThickness = new Thickness(0);
        _tabs.Padding = new Thickness(0);
        _tabs.Margin = new Thickness(0);
        _tabs.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _tabs.VerticalContentAlignment = VerticalAlignment.Stretch;
        _tabs.Template = new FuncControlTemplate<TabControl>((_, _) => new Border
        {
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Child = _tabContentHost
        });
        _tabs.Items.Add(CreateTabItem("\uE80F", "Overview", BuildOverviewTab(), "Monitoring"));
        _tabs.Items.Add(CreateTabItem("\uE895", "Interception", BuildTorrentsTab()));
        _tabs.Items.Add(CreateTabItem("\uE768", "Simulation", BuildSimulationTab(), "Control", divider: true));
        _tabs.Items.Add(CreateTabItem("\uE81C", "Activity", BuildActivityTab()));
        _tabs.Items.Add(CreateTabItem("\uE713", "Settings", BuildOptionsTab(), "System", divider: true));
        _tabs.Items.Add(CreateTabItem("\uE83D", "Platform", BuildPlatformTab()));
        _tabContentHost.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _tabContentHost.VerticalContentAlignment = VerticalAlignment.Stretch;
        _tabContentHost.Content = (_tabs.SelectedItem as TabItem)?.Content;
        _tabs.SelectionChanged += (_, _) =>
        {
            _tabContentHost.Content = (_tabs.SelectedItem as TabItem)?.Content;
            if (_tabs.SelectedIndex != 1)
                _interceptionOnboardingCoachmark.IsVisible = false;
            if (_tabs.SelectedIndex != 2)
                _simulationOnboardingCoachmark.IsVisible = false;
            RefreshNavigationStyles();
            if (_tabs.SelectedIndex == 2 && _simulationRowsRefreshPending)
            {
                _simulationRowsRefreshPending = false;
                RefreshSimulationRows();
            }
            if (_tabs.SelectedIndex == 1 && _torrentsRefreshPending)
            {
                _torrentsRefreshPending = false;
                RefreshTorrents();
            }
            if (_tabs.SelectedIndex == 0)
                UpdateOverviewMetrics();
        };

        var navigation = BuildNavigation();
        var body = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("250,*"),
            Children =
            {
                Place(navigation, column: 0),
                Place(_tabs, column: 1),
                Place(BuildOnboardingOverlayReference(), column: 0),
                Place(BuildInterceptionOnboardingCoachmark(), column: 1),
                Place(BuildSimulationOnboardingCoachmark(), column: 1)
            }
        };
        Grid.SetColumnSpan(_onboardingOverlay, 2);
        _onboardingOverlay.SetValue(Panel.ZIndexProperty, 100);
        _interceptionOnboardingCoachmark.SetValue(Panel.ZIndexProperty, 80);
        _simulationOnboardingCoachmark.SetValue(Panel.ZIndexProperty, 80);
        RefreshNavigationStyles();

        return new Grid
        {
            Background = XRatioPalette.Canvas,
            RowDefinitions = new RowDefinitions("66,*"),
            Children =
            {
                BuildHeader(),
                Place(body, row: 1)
            }
        };
    }
}
