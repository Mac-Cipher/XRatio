using System.Net;
using System.Net.Sockets;
using System.Text;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;
using XRatio.Core.Simulation;
using XRatio.Core.Torrents;

namespace XRatio.Core.Tests;

public sealed class ReliabilityRegressionTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "XRatio.Tests", Guid.NewGuid().ToString("N"));

    public ReliabilityRegressionTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Settings_WithMaximumTrackedTorrents_RemainReadable()
    {
        var torrents = Enumerable.Range(0, XRatioSettings.MaxPersistedTorrents)
            .Select(index => new PersistedTorrentState(
                index.ToString("X40"), "tracker.example.test:2710",
                long.MaxValue, long.MaxValue, long.MaxValue, long.MaxValue,
                long.MaxValue, long.MaxValue, long.MaxValue,
                int.MaxValue, int.MaxValue, DateTimeOffset.UtcNow))
            .ToArray();
        var store = new JsonSettingsStore(_directory);
        await store.SaveAsync(new XRatioSettings { ListenPort = 48123, PersistedTorrents = torrents });

        var loaded = await store.LoadAsync();

        Assert.Equal(SettingsLoadSource.Json, store.LastLoadSource);
        Assert.Equal(48123, loaded.ListenPort);
        Assert.Equal(torrents.Length, loaded.PersistedTorrents.Count);
    }

    [Fact]
    public async Task Settings_WithLegacyRemoteListening_LoadAsLocalOnly()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_directory, "settings.json"),
            """{"ListenPort":48123,"OnlyLocalConnections":false}""");

        var loaded = await new JsonSettingsStore(_directory).LoadAsync();

        Assert.True(loaded.OnlyLocalConnections);
        Assert.Equal(48123, loaded.ListenPort);
    }

    [Fact]
    public async Task TclSettings_WithRemoteListening_ImportAsLocalOnly()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_directory, "settings.dat"), "listen_port 48123 only_local 0");

        var loaded = await new JsonSettingsStore(_directory).LoadAsync();

        Assert.True(loaded.OnlyLocalConnections);
        Assert.Equal(48123, loaded.ListenPort);
    }

    [Fact]
    public async Task Settings_WhenPrimaryIsMissing_UseBackup()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_directory, "settings.json.bak"), """{"ListenPort":48123}""");
        var store = new JsonSettingsStore(_directory);

        Assert.Equal(48123, (await store.LoadAsync()).ListenPort);
        Assert.Equal(SettingsLoadSource.JsonBackup, store.LastLoadSource);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Settings_RejectNonFiniteMultipliers(double value) =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new XRatioSettings { BoostKiBPerSecond = value }.Validate());

    [Fact]
    public void SessionTotals_SaturateInsteadOfThrowingOnExit()
    {
        var snapshot = new TorrentSnapshot(
            "hash", "tracker", 0, 0, 0, 0, 0, 0,
            long.MaxValue, long.MaxValue, long.MaxValue, long.MaxValue, 0, 0, null);

        var result = SessionStatistics.AddSessionTotals(
            new XRatioSettings { LifetimeActualUploaded = 10 }, [snapshot, snapshot], TimeSpan.FromSeconds(1));

        Assert.Equal(long.MaxValue, result.LifetimeActualUploaded);
    }

    [Fact]
    public async Task Stop_WhenTrackerTimesOut_CompletesInsteadOfThrowing()
    {
        await using var session = new SimulationSession(CreateOptions(), new ScriptedTracker(
            trackerEvent => trackerEvent == TrackerEvent.Stopped ? new TaskCanceledException("timeout") : null));
        await session.StartAsync();

        await session.StopAsync();

        Assert.Equal(SimulationState.Stopped, session.State);
        Assert.Equal("timeout", session.Snapshot.LastError);
    }

    [Fact]
    public async Task StoppedSession_DoesNotKeepAccumulatingRuntime()
    {
        await using var session = new SimulationSession(CreateOptions(), new ScriptedTracker(_ => null));
        await session.StartAsync();
        await session.StopAsync();

        var runtime = session.Snapshot.Runtime;
        await Task.Delay(50);

        Assert.Equal(runtime, session.Snapshot.Runtime);
    }

    [Fact]
    public async Task TrackerClient_TimesOutWhenResponseBodyStalls()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(timeout.Token);
            await using var stream = client.GetStream();
            _ = await stream.ReadAsync(new byte[4096], timeout.Token);
            await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 100\r\n\r\nd8:"u8.ToArray(), timeout.Token);
            try { await Task.Delay(Timeout.Infinite, timeout.Token); } catch (OperationCanceledException) { }
        });
        try
        {
            using var trackerClient = new TrackerClient(TimeSpan.FromMilliseconds(500));
            var tracker = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/announce");

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                trackerClient.AnnounceAsync(CreateAnnounce(tracker), timeout.Token));

            Assert.False(timeout.IsCancellationRequested);
        }
        finally
        {
            timeout.Cancel();
            await server;
            listener.Stop();
        }
    }

    [Fact]
    public void TrackerUri_KeepsEscapingAndIgnoresFragment()
    {
        var uri = TrackerClient.BuildUri(CreateAnnounce(
            new Uri("https://tracker.test/announce?key=a%20b%22c#fragment")));

        Assert.StartsWith(
            "https://tracker.test/announce?key=a%20b%22c&info_hash=%00%11", uri.AbsoluteUri, StringComparison.Ordinal);
        Assert.Empty(uri.Fragment);
    }

    [Fact]
    public async Task TorrentIdentity_AcceptsDistinctBinaryDictionaryKeys()
    {
        // BitTorrent v2 "piece layers" uses raw hashes as dictionary keys.
        byte[] torrent =
        [
            .. "d4:infod4:name4:demoe12:piece layersd2:"u8, 0xFE, 0xFE, .. "1:a2:"u8, 0xFF, 0xFF, .. "1:bee"u8
        ];
        var path = Path.Combine(_directory, "v2.torrent");
        await File.WriteAllBytesAsync(path, torrent);

        Assert.True(TorrentMetadata.TryLoadIdentity(path, out var identity));
        Assert.Equal("demo", identity?.Name);
    }

    private static TrackerAnnounce CreateAnnounce(Uri tracker) => new(
        tracker, "00112233445566778899AABBCCDDEEFF00112233", "-qB5100-123456789012",
        6881, 0, 0, 0, 200, "deadbeef", TrackerEvent.Started,
        ClientProfileCatalog.Get("qbittorrent-5.1"), new SimulationProxyOptions());

    internal static SimulationOptions CreateOptions(long downloadRate = 0)
    {
        var tracker = new Uri("https://tracker.test/announce");
        return new SimulationOptions
        {
            Torrent = new TorrentMetadata("demo.torrent", "Demo", new string('A', 40), 1024, 1, true, [tracker]),
            Tracker = tracker,
            UploadBytesPerSecond = 0,
            DownloadBytesPerSecond = downloadRate,
            RandomUploadEnabled = false,
            RandomDownloadEnabled = false
        };
    }

    internal sealed class ScriptedTracker(Func<TrackerEvent, Exception?> script) : ITrackerClient
    {
        public Task<TrackerAnnounceResult> AnnounceAsync(TrackerAnnounce announce, CancellationToken cancellationToken) =>
            script(announce.Event) is { } failure
                ? Task.FromException<TrackerAnnounceResult>(failure)
                : Task.FromResult(new TrackerAnnounceResult(1800, 1, 1));
    }
}