using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;
using XRatio.Core.Platform;
using XRatio.Core.Simulation;
using XRatio.Core.Torrents;
using XRatio.Desktop.Platform;

namespace XRatio.Desktop.Tests;

public sealed class DesktopReliabilityTests
{
    private const string Passkey = "a5cec0505c4f7fc403964aac30f80b32";

    [Theory]
    [InlineData($"https://tracker.example/{Passkey}/announce", "https://tracker.example/••••••••/announce")]
    [InlineData($"http://tracker.example:2710/{Passkey}", "http://tracker.example:2710/••••••••")]
    [InlineData("https://tracker.example/announce.php", "https://tracker.example/announce.php")]
    public void MaskTrackerUrl_HidesPasskeyWhereverItAppears(string tracker, string expected) =>
        Assert.Equal(expected, MainWindow.MaskTrackerUrl(tracker));

    [Fact]
    public void ParseRelease_IgnoresLinksOutsideTheOfficialRepository()
    {
        using var document = JsonDocument.Parse("""
            {
              "tag_name": "v9.0.0",
              "html_url": "file:///C:/Windows/System32/calc.exe",
              "assets": [
                { "name": "XRatio.exe", "browser_download_url": "https://evil.example/XRatio.exe" },
                { "name": "XRatio.zip", "browser_download_url": "https://evil.example/XRatio.zip" }
              ]
            }
            """);

        var result = UpdateChecker.ParseRelease("1.0.0", document.RootElement);

        Assert.True(result.IsUpdateAvailable);
        Assert.Null(result.ReleaseUri);
        Assert.Null(result.DownloadUri);
        Assert.Null(result.ExecutableDownloadUri);
    }

    [Fact]
    public void ExitBeforeSettingsLoad_DoesNotOverwriteTheProfile()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(ExitBeforeSettingsLoad_DoesNotOverwriteTheProfileCore);
    }

    private static void ExitBeforeSettingsLoad_DoesNotOverwriteTheProfileCore()
    {
        var store = new TrackingStore();
        var shutdowns = 0;
        var window = CreateWindow(store, () => shutdowns++);

        // Every step completes synchronously here; the bound only guards the test.
        Assert.True(window.PrepareForExitAsync().Wait(TimeSpan.FromSeconds(10)));

        Assert.Equal(0, store.Saves);
        Assert.Equal(1, shutdowns);
    }

    [Fact]
    public void TrayIcon_IsCreatedInTheSystem()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(TrayIcon_IsCreatedInTheSystemCore);
    }

    private static void TrayIcon_IsCreatedInTheSystemCore()
    {
        // A tray icon object alone shows nothing: the hidden window would then
        // have no visible way back.
        using var tray = ((App)Application.Current!).CreateTrayIcon(
            CreateWindow(new TrackingStore(), static () => { }));

        Assert.NotNull(tray.NativeMenuExporter);
    }

    [Fact]
    public void ExitStillCompletesWhenSavingFails()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(ExitStillCompletesWhenSavingFailsCore);
    }

    private static void ExitStillCompletesWhenSavingFailsCore()
    {
        var shutdowns = 0;
        var window = CreateWindow(new TrackingStore { Fail = true }, () => shutdowns++);
        Field("_settingsLoaded").SetValue(window, true);

        // Every step completes synchronously here; the bound only guards the test.
        Assert.True(window.PrepareForExitAsync().Wait(TimeSpan.FromSeconds(10)));

        Assert.Equal(1, shutdowns);
    }

    [Fact]
    public void LiveSimulationUpdate_KeepsTheUsersSelection()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(LiveSimulationUpdate_KeepsTheUsersSelectionCore);
    }

    private static void LiveSimulationUpdate_KeepsTheUsersSelectionCore()
    {
        var window = CreateWindow(new TrackingStore(), static () => { });
        var selected = AddSimulation(window, "A");
        var updated = AddSimulation(window, "B");
        var list = (ListBox)Field("_simulations").GetValue(window)!;
        ((TabControl)Field("_tabs").GetValue(window)!).SelectedIndex = 2;
        list.SelectedItem = list.Items.OfType<ListBoxItem>().Single(item => RowId(item) == selected);

        Field("_pendingSimulationRefreshId").SetValue(window, updated);
        Method("DrainSimulationRowsRefresh").Invoke(window, null);

        Assert.Equal(selected, RowId((ListBoxItem)list.SelectedItem!));
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task RemoveTrust_DeletesThePersistedPrivateKey()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var directory = new TemporaryDirectory();
        using var service = new WindowsCertificateAuthorityService(directory.FullPath);
        string? keyName = null;
        CngProvider? provider = null;
        try
        {
            using var leaf = await service.GetServerCertificateAsync("tracker.test");
            using var metadata = JsonDocument.Parse(
                await File.ReadAllTextAsync(Path.Combine(directory.FullPath, "tls", "ca.json")));
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            using var root = store.Certificates.Find(
                X509FindType.FindByThumbprint,
                metadata.RootElement.GetProperty("Thumbprint").GetString()!,
                validOnly: false).Single();
            using var key = Assert.IsType<RSACng>(root.GetRSAPrivateKey());
            keyName = key.Key.KeyName;
            provider = key.Key.Provider;
            Assert.True(CngKey.Exists(keyName!, provider!));
        }
        finally
        {
            await service.RemoveTrustAsync();
        }

        Assert.False(CngKey.Exists(keyName!, provider!));
    }

    [Fact]
    public void AutostartChange_EnablesSavingFromThePlatformTab()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(AutostartChange_EnablesSavingFromThePlatformTabCore);
    }

    private static void AutostartChange_EnablesSavingFromThePlatformTabCore()
    {
        var window = CreateWindow(new TrackingStore(), static () => { });
        Method("PopulateForm").Invoke(window, [new XRatioSettings()]);
        Field("_settingsLoaded").SetValue(window, true);
        Method("MarkSettingsSaved").Invoke(window, null);
        var platform = (ScrollViewer)Field("_platformScroller").GetValue(window)!;
        var save = ((StackPanel)platform.Content!).Children.OfType<Grid>()
            .SelectMany(row => row.Children.OfType<Button>())
            .Single(button => Equals(button.Tag, "PlatformSaveAction"));
        Assert.False(save.IsEnabled);

        var autostart = (CheckBox)Field("_autoStart").GetValue(window)!;
        autostart.IsChecked = autostart.IsChecked != true;

        Assert.True(save.IsEnabled);
    }

    [Fact]
    public void Guide_ShowsTheConfiguredPort()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(static () =>
            {
                var text = new TextBlock { Text = "Host 127.0.0.1, port 3773." };
                MainWindow.ApplyGuidePort(new StackPanel { Children = { text } }, 48123);
                Assert.Equal("Host 127.0.0.1, port 48123.", text.Text);
            });
    }

    [Fact]
    public void TorrentUpdate_ReusesUnchangedRowsAndKeepsSelection()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(TorrentUpdate_ReusesUnchangedRowsAndKeepsSelectionCore);
    }

    private static void TorrentUpdate_ReusesUnchangedRowsAndKeepsSelectionCore()
    {
        var window = CreateWindow(new TrackingStore(), static () => { });
        var transformer = (AnnounceTransformer)Field("_transformer").GetValue(window)!;
        var list = (ListBox)Field("_torrents").GetValue(window)!;
        var start = DateTimeOffset.UtcNow;
        void Announce(char hash, int second) => transformer.Transform(
            new Uri($"http://tracker.test/announce?info_hash={new string(hash, 40)}&downloaded=0&uploaded={second}&left=0"),
            new XRatioSettings(), now: start.AddSeconds(second));
        foreach (var (hash, index) in "ABC".Select((hash, index) => (hash, index)))
            Announce(hash, index);
        Method("RenderTorrents").Invoke(window, [false]);
        var before = list.Items.Cast<ListBoxItem>().ToArray();
        list.SelectedItem = before[2];

        Announce('A', 10);
        Method("RenderTorrents").Invoke(window, [false]);

        var after = list.Items.Cast<ListBoxItem>().ToArray();
        Assert.Equal(3, after.Length);
        Assert.NotSame(before[2], after[0]);
        Assert.Same(before[0], after[1]);
        Assert.Same(before[1], after[2]);
        Assert.Same(after[0], list.SelectedItem);
    }

    [Fact]
    public void BlockedHttpsTracker_ShowsAnAlertUntilTheCertificateIsTrusted()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(static () =>
            {
                var window = CreateWindow(new TrackingStore(), static () => { });
                var banner = (Border)Field("_httpsBlockedBanner").GetValue(window)!;
                Assert.False(banner.IsVisible);

                Method("ShowHttpsBlocked").Invoke(window, ["tracker.test"]);
                Assert.True(banner.IsVisible);
                Assert.Contains("tracker.test", ((TextBlock)Field("_httpsBlockedDetail").GetValue(window)!).Text);

                Field("_certificateTrusted").SetValue(window, true);
                Method("RefreshHttpsBlockedBanner").Invoke(window, null);
                Assert.False(banner.IsVisible);
            });
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, "CN=XRatio", true)]
    [InlineData("CN=XRatio", "CN=XRatio", true)]
    [InlineData("CN=XRatio", "CN=Other", false)]
    [InlineData("CN=XRatio", null, false)]
    public void SignedBuild_OnlyAcceptsItsOwnPublisher(string? current, string? update, bool accepted) =>
        Assert.Equal(accepted, UpdateInstaller.IsPublisherAccepted(current, update));

    [Fact]
    [SupportedOSPlatform("windows")]
    public void TrustedPublisher_RequiresAnIntactSignature()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var directory = new TemporaryDirectory();
        var signed = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        var tampered = Path.Combine(directory.FullPath, "tampered.exe");
        var bytes = File.ReadAllBytes(signed);
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(tampered, bytes);

        Assert.Contains("Microsoft", AuthenticodeSignature.GetTrustedPublisher(signed), StringComparison.Ordinal);
        Assert.Null(AuthenticodeSignature.GetTrustedPublisher(tampered));
        Assert.Null(AuthenticodeSignature.GetTrustedPublisher(typeof(MainWindow).Assembly.Location));
    }

    [Fact]
    public void BusyPort_StillChecksForUpdatesAndFinishesStarting()
    {
        if (OperatingSystem.IsWindows())
            AvaloniaTestThread.Run(BusyPort_StillChecksForUpdatesAndFinishesStartingCore);
    }

    private static void BusyPort_StillChecksForUpdatesAndFinishesStartingCore()
    {
        using var directory = new TemporaryDirectory();
        var other = new TcpListener(IPAddress.Loopback, 0) { ExclusiveAddressUse = true };
        other.Start();
        var profile = Environment.GetEnvironmentVariable("XRATIO_PROFILE_DIR");
        var context = SynchronizationContext.Current;
        try
        {
            Environment.SetEnvironmentVariable("XRATIO_PROFILE_DIR", directory.FullPath);
            // The synthetic update has no download, so nothing can be installed.
            Environment.SetEnvironmentVariable(UpdateChecker.TestUpdateVersionEnvironmentVariable, "99.0.0");
            SynchronizationContext.SetSynchronizationContext(new AvaloniaSynchronizationContext());
            var window = CreateWindow(
                new TrackingStore
                {
                    Settings = new XRatioSettings { ListenPort = ((IPEndPoint)other.LocalEndpoint).Port }
                },
                static () => { });

            typeof(MainWindow).GetMethod(
                "OnOpened",
                BindingFlags.Instance | BindingFlags.NonPublic,
                [typeof(object), typeof(EventArgs)])!.Invoke(window, [null, EventArgs.Empty]);
            var waited = Stopwatch.StartNew();
            while (!window.IsUpdateAvailable && waited.Elapsed < TimeSpan.FromSeconds(30))
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(10);
            }

            Assert.True(((Border)Field("_startupFailureBanner").GetValue(window)!).IsVisible);
            Assert.True((bool)Field("_torrentClientDetectionComplete").GetValue(window)!);
            Assert.True(window.IsUpdateAvailable);
            Assert.True(((Button)Field("_updateIndicator").GetValue(window)!).IsVisible);
            ((DispatcherTimer)Field("_updateTimer").GetValue(window)!).Stop();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
            Environment.SetEnvironmentVariable(UpdateChecker.TestUpdateVersionEnvironmentVariable, null);
            Environment.SetEnvironmentVariable("XRATIO_PROFILE_DIR", profile);
            other.Stop();
        }
    }

    [Theory]
    [InlineData(true, false, null, true)] // The check at startup failed: try again.
    [InlineData(true, false, 1, false)]
    [InlineData(true, false, 6, true)]
    [InlineData(true, true, 6, false)] // The badge is already there.
    [InlineData(false, false, null, false)]
    public void BackgroundUpdateCheck_RunsOnlyWhenItIsDue(
        bool enabled, bool updateKnown, int? hoursSinceLastCheck, bool due)
    {
        var now = DateTimeOffset.UtcNow;
        var last = hoursSinceLastCheck is { } hours ? now.AddHours(-hours) : (DateTimeOffset?)null;
        Assert.Equal(due, MainWindow.ShouldCheckInBackground(enabled, updateKnown, last, now));
    }

    private static Guid AddSimulation(MainWindow window, string name)
    {
        var tracker = new Uri("https://tracker.test/announce");
        var entry = Method("AddSimulationEntry").Invoke(window, [new SimulationOptions
        {
            Torrent = new TorrentMetadata($"{name}.torrent", name, new string('A', 40), 1024, 1, true, [tracker]),
            Tracker = tracker
        }, null])!;
        return ((SimulationSession)entry.GetType().GetProperty("Session")!.GetValue(entry)!).Id;
    }

    private static Guid RowId(ListBoxItem item) =>
        (Guid)item.Tag!.GetType().GetProperty("Id")!.GetValue(item.Tag)!;

    private static FieldInfo Field(string name) =>
        typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static MethodInfo Method(string name) =>
        typeof(MainWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static MainWindow CreateWindow(ISettingsStore store, Action shutdown) =>
        new(store, new UnsupportedAutostartService(), new DeferredCertificateAuthorityService(), shutdown);

    private sealed class TrackingStore : ISettingsStore
    {
        public int Saves { get; private set; }
        public bool Fail { get; init; }
        public XRatioSettings Settings { get; init; } = new();
        public SettingsLoadSource LastLoadSource => SettingsLoadSource.Defaults;

        public Task<XRatioSettings> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Settings);

        public Task SaveAsync(XRatioSettings settings, CancellationToken cancellationToken = default)
        {
            Saves++;
            return Fail ? Task.FromException(new IOException("disk full")) : Task.CompletedTask;
        }
    }

    internal sealed class TemporaryDirectory : IDisposable
    {
        public string FullPath { get; } = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "XRatio.Tests", Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(FullPath, recursive: true);
    }
}