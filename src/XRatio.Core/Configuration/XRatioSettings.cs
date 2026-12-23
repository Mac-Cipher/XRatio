using XRatio.Core.Announcements;
using XRatio.Core.Simulation;

namespace XRatio.Core.Configuration;

public sealed record SimulationFormSettings
{
    public string? TorrentPath { get; init; }
    public string? Tracker { get; init; }
    public string AccountName { get; init; } = string.Empty;
    public string ClientProfileId { get; init; } = SimulationDefaults.ClientProfileId;
    public string UploadKiBPerSecond { get; init; } = SimulationDefaults.UploadKiBPerSecond.ToString();
    public string DownloadKiBPerSecond { get; init; } = SimulationDefaults.DownloadKiBPerSecond.ToString();
    public bool RandomUploadEnabled { get; init; } = true;
    public string RandomUploadMinimumKiBPerSecond { get; init; } = SimulationDefaults.RandomUploadMinimumKiBPerSecond.ToString();
    public string RandomUploadMaximumKiBPerSecond { get; init; } = SimulationDefaults.RandomUploadMaximumKiBPerSecond.ToString();
    public bool RandomDownloadEnabled { get; init; } = true;
    public string RandomDownloadMinimumKiBPerSecond { get; init; } = SimulationDefaults.RandomDownloadMinimumKiBPerSecond.ToString();
    public string RandomDownloadMaximumKiBPerSecond { get; init; } = SimulationDefaults.RandomDownloadMaximumKiBPerSecond.ToString();
    public string CompletedPercent { get; init; } = SimulationDefaults.InitialCompletedPercent.ToString();
    // Distinguishes an intentional value from the legacy 100% form default.
    // Older settings files omit this property and are migrated by the desktop form.
    public bool CompletedPercentCustomized { get; init; }
    public string ListeningPort { get; init; } = "6881";
    public string PeersRequested { get; init; } = "200";
    public string AnnounceIntervalSeconds { get; init; } = "1800";
    public int StopMode { get; init; }
    public string StopValue { get; init; } = string.Empty;
    public string StopTimerUnit { get; init; } = "Minutes";
    public string ProxyAddress { get; init; } = string.Empty;
    public string ProxyUsername { get; init; } = string.Empty;
}

public sealed record XRatioSettings
{
    public const int MaxPersistedTorrents = 2048;
    public string ThemeMode { get; init; } = "Light";
    public string AccentColor { get; init; } = "Blue";
    public string TrayIconStyle { get; init; } = "Color";
    public string Language { get; init; } = "English";
    public bool ShowTrayIcon { get; init; } = true;
    public bool OnboardingDismissed { get; init; }
    public IReadOnlyList<string> OnboardingCompletedSteps { get; init; } =
        Array.Empty<string>();
    public int ListenPort { get; init; } = 3773;
    public bool OnlyTrackerTraffic { get; init; } = true;
    public bool OnlyLocalConnections { get; init; } = true;
    public bool ProxyDebugLogging { get; init; }
    public bool StartMinimized { get; init; } = true;
    public bool AutoStart { get; init; } = true;
    public bool CheckUpdatesOnStartup { get; init; } = true;
    public int MinimumPeers { get; init; } = 5;
    public double UploadPerDownloadMinimum { get; init; }
    public double UploadPerDownloadMaximum { get; init; } = 0.05;
    public double UploadPerUploadMinimum { get; init; } = 4.0;
    public double UploadPerUploadMaximum { get; init; } = 8.0;
    public double BoostKiBPerSecond { get; init; } = 15;
    public int BoostChancePercent { get; init; } = 5;
    public bool ReportDownloadAsZero { get; init; } = true;
    public bool PretendToSeed { get; init; } = true;
    public long LifetimeRuntimeSeconds { get; init; }
    public long LifetimeActualDownloaded { get; init; }
    public long LifetimeActualUploaded { get; init; }
    public long LifetimeReportedDownloaded { get; init; }
    public long LifetimeReportedUploaded { get; init; }
    public int Sessions { get; init; }
    public SimulationFormSettings SimulationForm { get; init; } = new();
    public IReadOnlyList<PersistedTorrentState> PersistedTorrents { get; init; } =
        Array.Empty<PersistedTorrentState>();

    public XRatioSettings Validate()
    {
        if (AccentColor is not ("Blue" or "Teal" or "Violet" or "Amber" or "Rose" or "Green"))
            throw new ArgumentOutOfRangeException(nameof(AccentColor));
        if (TrayIconStyle is not ("Color" or "Monochrome"))
            throw new ArgumentOutOfRangeException(nameof(TrayIconStyle));
        if (!OnlyLocalConnections)
            throw new InvalidOperationException("Remote proxy listening is disabled because it has no authentication boundary.");
        if (ListenPort is < 1 or > 65534)
            throw new ArgumentOutOfRangeException(nameof(ListenPort));
        if (MinimumPeers is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(MinimumPeers));
        if (BoostChancePercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(BoostChancePercent));
        if (!IsFiniteNonNegative(UploadPerDownloadMinimum) ||
            !IsFiniteNonNegative(UploadPerDownloadMaximum) ||
            !IsFiniteNonNegative(UploadPerUploadMinimum) ||
            !IsFiniteNonNegative(UploadPerUploadMaximum) ||
            !IsFiniteNonNegative(BoostKiBPerSecond))
            throw new ArgumentOutOfRangeException(nameof(XRatioSettings));
        if (LifetimeRuntimeSeconds < 0 || LifetimeActualDownloaded < 0 ||
            LifetimeActualUploaded < 0 || LifetimeReportedDownloaded < 0 ||
            LifetimeReportedUploaded < 0 || Sessions < 0)
            throw new ArgumentOutOfRangeException(nameof(XRatioSettings));
        if (PersistedTorrents is null)
            throw new ArgumentNullException(nameof(PersistedTorrents));
        if (PersistedTorrents.Count > MaxPersistedTorrents)
            throw new ArgumentOutOfRangeException(nameof(PersistedTorrents));
        if (OnboardingCompletedSteps is null)
            throw new ArgumentNullException(nameof(OnboardingCompletedSteps));
        if (OnboardingCompletedSteps.Count > 32 ||
            OnboardingCompletedSteps.Any(step =>
                string.IsNullOrWhiteSpace(step) || step.Length > 64))
            throw new ArgumentOutOfRangeException(nameof(OnboardingCompletedSteps));
        if (SimulationForm is null)
            throw new ArgumentNullException(nameof(SimulationForm));
        if (SimulationForm.StopMode is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(SimulationForm.StopMode));
        if (SimulationForm.StopTimerUnit is not ("Minutes" or "Hours"))
            throw new ArgumentOutOfRangeException(nameof(SimulationForm.StopTimerUnit));
        if (PersistedTorrents.Any(state =>
                state is null ||
                state.ActualFirstLeft < 0 ||
                state.ActualDownloaded < 0 ||
                state.ActualUploaded < 0 ||
                state.ActualLeft < 0 ||
                state.ReportedDownloaded < 0 ||
                state.ReportedUploaded < 0 ||
                state.ReportedLeft < 0 ||
                state.CompletePeers < 0 ||
                state.IncompletePeers < 0))
            throw new ArgumentOutOfRangeException(nameof(PersistedTorrents));
        return this;
    }

    // NaN compares false against every bound and cannot be serialized to JSON,
    // so a plain "< 0" check would accept a value that breaks every later save.
    private static bool IsFiniteNonNegative(double value) =>
        double.IsFinite(value) && value >= 0;
}
