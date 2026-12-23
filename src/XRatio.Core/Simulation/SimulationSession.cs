namespace XRatio.Core.Simulation;

public sealed class SimulationSession : IAsyncDisposable
{
    private static readonly TimeSpan SimulationTick = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaximumRetryDelay = TimeSpan.FromMinutes(15);
    private readonly ITrackerClient _trackerClient;
    private readonly bool _ownsTrackerClient;
    private readonly ISimulationTickSource _tickSource;
    private readonly SimulationOptions _options;
    private readonly ClientProfile _profile;
    private readonly SimulationCounters _counters;
    private readonly string _peerId;
    private readonly string _key;
    private readonly Random _random;
    private readonly TimeSpan _initialRetryDelay;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private readonly object _disposeGate = new();
    private CancellationTokenSource? _runCancellation;
    private Task? _runTask;
    private ISimulationTickSubscription? _tickSubscription;
    private Task? _disposeTask;
    private DateTimeOffset? _startedAt;
    private DateTimeOffset? _endedAt;
    private DateTimeOffset? _nextAnnounce;
    private long _currentUploadRate;
    private long _currentDownloadRate;
    private int _seeders;
    private int _leechers;
    private string? _lastError;
    private bool _completionPending;
    private bool _completedAnnounced;
    private int _announceFailures;

    public SimulationSession(
        SimulationOptions options,
        ITrackerClient? trackerClient = null,
        Random? random = null,
        ISimulationTickSource? tickSource = null,
        TimeSpan? initialRetryDelay = null,
        SimulationProgress? progress = null)
    {
        _initialRetryDelay = initialRetryDelay ?? TimeSpan.FromSeconds(30);
        _options = options.Validate();
        if (trackerClient is null)
        {
            _trackerClient = new TrackerClient();
            _ownsTrackerClient = true;
        }
        else
        {
            _trackerClient = trackerClient;
        }
        _profile = ClientProfileCatalog.Get(options.ClientProfileId);
        _counters = progress is null
            ? new SimulationCounters(options.Torrent.TotalSize, options.InitialCompletedPercent)
            : new SimulationCounters(options.Torrent.TotalSize, progress);
        _peerId = _profile.CreatePeerId();
        _key = ClientProfile.CreateKey();
        _random = random ?? Random.Shared;
        _tickSource = tickSource ?? SimulationTickHub.Shared;
        Id = Guid.NewGuid();
        State = SimulationState.Stopped;
        _currentUploadRate = options.UploadBytesPerSecond;
        _currentDownloadRate = options.DownloadBytesPerSecond;
    }

    public Guid Id { get; }
    public SimulationState State { get; private set; }
    public event EventHandler<SimulationSnapshot>? Updated;
    public event EventHandler<string>? Logged;

    public SimulationSnapshot Snapshot => new(
        Id,
        _options.Torrent.Name,
        _options.Torrent.InfoHashHex,
        _options.Tracker.ToString(),
        _profile.DisplayName,
        State,
        _counters.Uploaded,
        _counters.Downloaded,
        _counters.Left,
        _currentUploadRate,
        _currentDownloadRate,
        _seeders,
        _leechers,
        _startedAt is { } started ? (_endedAt ?? DateTimeOffset.UtcNow) - started : TimeSpan.Zero,
        _nextAnnounce,
        _lastError)
    {
        AccountName = _options.AccountName
    };

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State is not SimulationState.Stopped and not SimulationState.Faulted)
                return;
            // A faulted run already ended, but still owns its cancellation source.
            await CleanupRunAsync().ConfigureAwait(false);
            State = SimulationState.Starting;
            Publish();
            try
            {
                var response = await AnnounceAsync(TrackerEvent.Started, cancellationToken).ConfigureAwait(false);
                ApplyResponse(response);
                _startedAt = DateTimeOffset.UtcNow;
                _endedAt = null;
                _runCancellation = new CancellationTokenSource();
                _tickSubscription = await _tickSource
                    .SubscribeAsync(_runCancellation.Token)
                    .ConfigureAwait(false);
                State = SimulationState.Running;
                _runTask = RunAsync(_runCancellation.Token);
                Log("Simulation started.");
                Publish();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await CleanupRunAsync().ConfigureAwait(false);
                State = SimulationState.Stopped;
                _nextAnnounce = null;
                Publish();
                throw;
            }
            catch (Exception exception)
            {
                await CleanupRunAsync().ConfigureAwait(false);
                State = SimulationState.Faulted;
                _lastError = exception.Message;
                Log($"Start failed: {exception.Message}");
                Publish();
                throw;
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State is SimulationState.Stopped or SimulationState.Stopping)
                return;
            State = SimulationState.Stopping;
            Publish();
            try
            {
                if (_runCancellation is not null)
                {
                    await _runCancellation.CancelAsync().ConfigureAwait(false);
                    if (_runTask is not null)
                    {
                        try { await _runTask.ConfigureAwait(false); }
                        catch (OperationCanceledException) { }
                    }
                    _runCancellation.Dispose();
                    _runCancellation = null;
                    _runTask = null;
                }
                await AnnounceAsync(TrackerEvent.Stopped, cancellationToken).ConfigureAwait(false);
            }
            // An HttpClient timeout surfaces as TaskCanceledException. Only a
            // cancellation requested by the caller may escape from here.
            catch (Exception exception) when (
                exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _lastError = exception.Message;
                Log($"Stop announce failed: {exception.Message}");
            }
            finally
            {
                State = SimulationState.Stopped;
                _endedAt ??= DateTimeOffset.UtcNow;
                _nextAnnounce = null;
                Log("Simulation stopped.");
                Publish();
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task UpdateNowAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State != SimulationState.Running)
                throw new InvalidOperationException("The simulation is not running.");
            ApplyResponse(await AnnounceAsync(TrackerEvent.None, cancellationToken).ConfigureAwait(false));
            Publish();
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var tickSubscription = _tickSubscription
            ?? throw new InvalidOperationException("The simulation tick subscription is not available.");
        try
        {
            while (await tickSubscription.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                UpdateRates();
                var completed = _counters.Advance(SimulationTick, _currentUploadRate, _currentDownloadRate);
                if (completed && !_completedAnnounced)
                    _completionPending = true;
                var announceDue = _nextAnnounce is { } next && DateTimeOffset.UtcNow >= next;
                if (announceDue || (completed && _completionPending))
                    await AnnounceProgressAsync(cancellationToken).ConfigureAwait(false);

                Publish();
                if (ShouldStop())
                {
                    _ = Task.Run(() => StopAsync(CancellationToken.None), CancellationToken.None);
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            State = SimulationState.Faulted;
            _endedAt = DateTimeOffset.UtcNow;
            _nextAnnounce = null;
            _lastError = exception.Message;
            Log($"Simulation failed: {exception.Message}");
            Publish();
        }
        finally
        {
            if (ReferenceEquals(_tickSubscription, tickSubscription))
                _tickSubscription = null;
            await tickSubscription.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task AnnounceProgressAsync(CancellationToken cancellationToken)
    {
        var trackerEvent = _completionPending ? TrackerEvent.Completed : TrackerEvent.None;
        try
        {
            ApplyResponse(await AnnounceAsync(trackerEvent, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception exception) when (
            !cancellationToken.IsCancellationRequested && IsTransientFailure(exception))
        {
            // A network blip must not end a long-running session. Retry with an
            // exponential backoff that never exceeds MaximumRetryDelay.
            var factor = Math.Pow(2, Math.Min(_announceFailures, 10));
            var delay = TimeSpan.FromTicks((long)Math.Min(
                MaximumRetryDelay.Ticks,
                _initialRetryDelay.Ticks * factor));
            _announceFailures++;
            _nextAnnounce = DateTimeOffset.UtcNow + delay;
            _lastError = exception.Message;
            Log($"Tracker announce failed: {exception.Message}");
            return;
        }

        if (trackerEvent == TrackerEvent.Completed)
        {
            _completionPending = false;
            _completedAnnounced = true;
            Log("Torrent reached 100%; completed announce sent.");
        }
    }

    private static bool IsTransientFailure(Exception exception) => exception switch
    {
        HttpRequestException { StatusCode: { } status } =>
            (int)status >= 500 || status is System.Net.HttpStatusCode.RequestTimeout or
                System.Net.HttpStatusCode.TooManyRequests,
        HttpRequestException or IOException or OperationCanceledException or
            System.Net.Sockets.SocketException => true,
        _ => false
    };

    private async Task CleanupRunAsync()
    {
        var cancellation = _runCancellation;
        if (cancellation is not null)
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
            if (_runTask is not null)
            {
                try { await _runTask.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }

            _runTask = null;
            _runCancellation = null;
            cancellation.Dispose();
        }

        var subscription = _tickSubscription;
        _tickSubscription = null;
        if (subscription is not null)
            await subscription.DisposeAsync().ConfigureAwait(false);
    }

    private Task<TrackerAnnounceResult> AnnounceAsync(TrackerEvent trackerEvent, CancellationToken cancellationToken) =>
        _trackerClient.AnnounceAsync(new TrackerAnnounce(
            _options.Tracker,
            _options.Torrent.InfoHashHex,
            _peerId,
            _options.Port,
            _counters.Uploaded,
            _counters.Downloaded,
            _counters.Left,
            _options.NumWant,
            _key,
            trackerEvent,
            _profile,
            _options.Proxy), cancellationToken);

    private void ApplyResponse(TrackerAnnounceResult response)
    {
        _seeders = response.Seeders;
        _leechers = response.Leechers;
        // The configured interval may slow announces down, but never makes them
        // more frequent than the tracker asked for.
        _nextAnnounce = DateTimeOffset.UtcNow.AddSeconds(
            Math.Max(_options.AnnounceIntervalSeconds, response.IntervalSeconds));
        _lastError = response.Warning;
        _announceFailures = 0;
    }

    private void UpdateRates()
    {
        _currentUploadRate = AddRandom(
            _options.UploadBytesPerSecond,
            _options.RandomUploadEnabled,
            _options.RandomUploadMinimumBytesPerSecond,
            _options.RandomUploadMaximumBytesPerSecond);
        _currentDownloadRate = AddRandom(
            _options.DownloadBytesPerSecond,
            _options.RandomDownloadEnabled,
            _options.RandomDownloadMinimumBytesPerSecond,
            _options.RandomDownloadMaximumBytesPerSecond);
    }

    private long AddRandom(long baseline, bool enabled, long minimum, long maximum)
    {
        if (baseline == 0 || !enabled)
            return baseline;
        var extra = minimum == maximum ? minimum : _random.NextInt64(minimum, maximum + 1);
        return Math.Min(SimulationOptions.MaximumTransferRateBytesPerSecond, baseline + extra);
    }

    private bool ShouldStop()
    {
        var runtime = _startedAt is { } started ? DateTimeOffset.UtcNow - started : TimeSpan.Zero;
        if (_options.MaximumRuntime is { } maxRuntime && runtime >= maxRuntime)
            return true;
        if (_options.MaximumUploadedBytes is { } maxUploaded && _counters.Uploaded >= maxUploaded)
            return true;
        if (_options.MaximumDownloadedBytes is { } maxDownloaded && _counters.Downloaded >= maxDownloaded)
            return true;
        return _options.MaximumRatio is { } maxRatio && _counters.Downloaded > 0 &&
            (double)_counters.Uploaded / _counters.Downloaded >= maxRatio;
    }

    private void Publish() => Updated?.Invoke(this, Snapshot);
    private void Log(string message) => Logged?.Invoke(this, message);

    public ValueTask DisposeAsync()
    {
        lock (_disposeGate)
        {
            _disposeTask ??= DisposeCoreAsync();
            return new ValueTask(_disposeTask);
        }
    }

    private async Task DisposeCoreAsync()
    {
        try
        {
            await StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _runCancellation?.Dispose();
            _runCancellation = null;
            var subscription = _tickSubscription;
            _tickSubscription = null;
            if (subscription is not null)
                await subscription.DisposeAsync().ConfigureAwait(false);
            if (_ownsTrackerClient && _trackerClient is IDisposable disposable)
                disposable.Dispose();
            _lifecycleGate.Dispose();
        }
    }
}
