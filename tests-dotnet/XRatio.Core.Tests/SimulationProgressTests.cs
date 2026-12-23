using XRatio.Core.Simulation;

namespace XRatio.Core.Tests;

public sealed class SimulationProgressTests
{
    [Fact]
    public async Task SavedProgress_IsRestoredAndAnnounced()
    {
        var directory = Path.Combine(Path.GetTempPath(), "XRatio.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var options = ReliabilityRegressionTests.CreateOptions();
            var store = new SimulationSessionStore(directory);
            var older = SavedSimulationSession.FromOptions(options, new SimulationProgress(5000, 700));
            await store.SaveAsync([older, older with { UploadedBytes = 1 }]);

            var saved = Assert.Single(await store.LoadAsync());
            var tracker = new RecordingTracker(1800);
            await using var session = new SimulationSession(options, tracker, progress: saved.Progress);
            await session.StartAsync();

            Assert.Equal(new SimulationProgress(5000, 700), saved.Progress);
            Assert.Equal((5000L, 700L, 324L), (tracker.Last!.Uploaded, tracker.Last.Downloaded, tracker.Last.Left));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Progress_IsLimitedToTheTorrentSize()
    {
        var counters = new SimulationCounters(1000, new SimulationProgress(-5, 9999));

        Assert.Equal((0L, 1000L, 0L), (counters.Uploaded, counters.Downloaded, counters.Left));
    }

    [Fact]
    public async Task OverlappingSaves_AllComplete()
    {
        var directory = Path.Combine(Path.GetTempPath(), "XRatio.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var options = ReliabilityRegressionTests.CreateOptions();
            var store = new SimulationSessionStore(directory);
            await Task.WhenAll(Enumerable.Range(0, 20).Select(index => Task.Run(() => store.SaveAsync(
                [SavedSimulationSession.FromOptions(options, new SimulationProgress(index, 0))]))));

            Assert.Single(await store.LoadAsync());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(3600, 60, 3600)]
    [InlineData(60, 1800, 1800)]
    [InlineData(0, 900, 900)]
    public async Task NextAnnounce_IsNeverEarlierThanTheTrackerAsked(int tracker, int configured, int expected)
    {
        await using var session = new SimulationSession(
            ReliabilityRegressionTests.CreateOptions() with { AnnounceIntervalSeconds = configured },
            new RecordingTracker(tracker));
        var before = DateTimeOffset.UtcNow;

        await session.StartAsync();

        Assert.InRange(
            (session.Snapshot.NextAnnounce!.Value - before).TotalSeconds, expected, expected + 10);
    }

    private sealed class RecordingTracker(int interval) : ITrackerClient
    {
        public TrackerAnnounce? Last { get; private set; }

        public Task<TrackerAnnounceResult> AnnounceAsync(TrackerAnnounce announce, CancellationToken cancellationToken)
        {
            if (announce.Event == TrackerEvent.Started)
                Last = announce;
            return Task.FromResult(new TrackerAnnounceResult(interval, 1, 1));
        }
    }
}