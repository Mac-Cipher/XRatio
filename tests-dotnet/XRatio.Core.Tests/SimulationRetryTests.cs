using System.Net;
using XRatio.Core.Simulation;

namespace XRatio.Core.Tests;

public sealed class SimulationRetryTests
{
    [Fact]
    public async Task TransientAnnounceFailure_KeepsRunningAndRetriesCompletion()
    {
        var attempts = 0;
        var delivered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tracker = new ReliabilityRegressionTests.ScriptedTracker(trackerEvent =>
        {
            if (trackerEvent != TrackerEvent.Completed)
                return null;
            if (++attempts == 1)
                return new HttpRequestException("network down");
            delivered.TrySetResult();
            return null;
        });
        await using var hub = new SimulationTickHub(TimeSpan.FromMilliseconds(20));
        await using var session = new SimulationSession(
            ReliabilityRegressionTests.CreateOptions(downloadRate: 2048),
            tracker,
            tickSource: hub,
            initialRetryDelay: TimeSpan.FromMilliseconds(50));

        await session.StartAsync();
        await delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(SimulationState.Running, session.State);
        Assert.Equal(2, attempts);
        await session.StopAsync();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(null)]
    public async Task PermanentRejection_StillFaultsTheSession(HttpStatusCode? status)
    {
        var tracker = new ReliabilityRegressionTests.ScriptedTracker(trackerEvent =>
            trackerEvent != TrackerEvent.Completed
                ? null
                : status is null
                    ? new InvalidOperationException("Tracker rejected the announce: banned")
                    : new HttpRequestException("rejected", null, status));
        await using var hub = new SimulationTickHub(TimeSpan.FromMilliseconds(20));
        await using var session = new SimulationSession(
            ReliabilityRegressionTests.CreateOptions(downloadRate: 2048), tracker, tickSource: hub);
        var faulted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Updated += (_, snapshot) =>
        {
            if (snapshot.State == SimulationState.Faulted)
                faulted.TrySetResult();
        };

        await session.StartAsync();

        await faulted.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}