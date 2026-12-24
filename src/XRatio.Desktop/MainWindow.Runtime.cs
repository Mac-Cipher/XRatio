using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;
using XRatio.Proxy;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_startupInitializationStarted)
            return;
        _startupInitializationStarted = true;

        try
        {
            _sessionStarted = DateTimeOffset.UtcNow;
            var loadedSettings = await _store.LoadAsync();
            // Keep the setting enabled even when an older profile persisted it
            // as false before this option became mandatory.
            _settings = SessionStatistics.StartSession(
                loadedSettings with { ReportDownloadAsZero = true });
            _language = UiText.Normalize(_settings.Language);
            ApplyTheme(_settings.ThemeMode, _settings.AccentColor);
            _transformer.Restore(_settings.PersistedTorrents);
            await _store.SaveAsync(_settings);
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
            LanguageChanged?.Invoke(_language);
            await RestoreSimulationFormAsync(_settings.SimulationForm);
            _settingsLoaded = true;
            MarkSettingsSaved();
            await LoadSimulationsAsync();
            AddActivity(_store.LastLoadSource switch
            {
                SettingsLoadSource.LegacyTcl =>
                    "Imported settings.dat into settings.json; the Tcl file was left unchanged.",
                SettingsLoadSource.LegacyTclBackup =>
                    "Imported settings.dat.bak after the primary Tcl settings were invalid; both Tcl files were left unchanged.",
                SettingsLoadSource.JsonBackup =>
                    "Loaded the JSON settings backup because settings.json was invalid.",
                SettingsLoadSource.Defaults => "Using default configuration.",
                _ => "Configuration loaded."
            });
            if (_autostart.Capability.IsSupported)
            {
                // The persisted preference is the default source of truth.
                // Keep a first-run checked state visible even before Windows
                // has a matching Run entry; an existing Run entry can still
                // surface as enabled when the preference was saved as false.
                _autoStart.IsChecked = _settings.AutoStart ||
                                       await _autostart.IsEnabledAsync();
            }
            await RefreshCertificateStatusAsync();
            var proxyStarted = true;
            try
            {
                await StartProxyAsync();
            }
            catch (Exception exception)
            {
                // A busy port only stops interception. Simulation, the guide and
                // update checks must still start.
                proxyStarted = false;
                ShowStartupFailure(exception);
            }
            // Process and PATH lookups can be slow (network paths), so they
            // must not hold the first interactive frame.
            _detectedTorrentClient = await Task.Run(TorrentClientDetector.Find);
            _torrentClientDetectionComplete = true;
            RefreshOnboarding();
            RefreshTorrents();
            // Initialization can update bound controls asynchronously. Reassert
            // the clean baseline once the first runtime state is ready.
            MarkSettingsSaved();
            ShowOnboarding();
            StartUpdateChecks();
            // Keep the window open when it has a startup error to show.
            if (!proxyStarted)
                return;
            _startupCompleted = true;
            HideAfterStartup();
        }
        catch (Exception exception)
        {
            ShowStartupFailure(exception);
        }
    }

    private void HideAfterStartup()
    {
        if (ShouldHideAfterStartup(
                IsTrayIconEnabled,
                _settings.StartMinimized,
                Environment.GetCommandLineArgs().Contains("--minimized"),
                _restoreRequested))
            Hide();
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_exiting)
            return;
        e.Cancel = true;
        if (ShouldHideOnWindowClose(IsTrayIconEnabled))
        {
            Hide();
            return;
        }

        // Without a notification area nothing could reopen a hidden window, so
        // closing it exits.
        await PrepareForExitAsync();
    }

    public async Task ToggleProxyAsync()
    {
        try
        {
            if (_proxy?.IsRunning == true)
                await StopProxyAsync();
            else
                await StartProxyAsync();
        }
        catch (Exception exception)
        {
            ShowStartupFailure(exception);
            _toggle.Content = L("Start");
            StyleButton(_toggle, ButtonTone.Primary, minWidth: 72);
            UpdateOverviewMetrics();
        }
    }

    public void ShowFromTray()
    {
        if (_exiting)
            return;

        _restoreRequested = true;
        _tabs.SelectedIndex = 0;
        WindowState = WindowState.Normal;
        Show();
        Activate();
        ShowOnboarding();
    }

    private string GetRunningProxyStatusText() =>
        _certificateTrusted
            ? $"HTTP/HTTPS active on 127.0.0.1:{_proxy?.BoundPort ?? _settings.ListenPort}"
            : $"HTTP active on 127.0.0.1:{_proxy?.BoundPort ?? _settings.ListenPort}";

    public void TogglePause()
    {
        if (_proxy?.IsRunning != true)
            return;

        _paused = !_paused;
        _pause.Content = L(_paused ? "Resume" : "Pause");
        SetStatus(_paused
            ? $"Paused on 127.0.0.1:{_proxy?.BoundPort ?? _settings.ListenPort}"
            : _proxy?.IsRunning == true
                ? GetRunningProxyStatusText()
                : "Proxy stopped");
        AddActivity(_paused
            ? "Rewriting paused; counters will not regress below previously reported values."
            : "Rewriting resumed.");
        UpdateOverviewMetrics();
        NotifyRuntimeStateChanged();
    }

    public async Task PrepareForExitAsync()
    {
        if (_exitStarted)
            return;
        _exitStarted = true;
        _exiting = true;
        _updateTimer.Stop();
        try
        {
            _simulationFormSaveCancellation?.Cancel();
            // Never write state that was not loaded first: exiting after a
            // failed startup would replace the saved profile with defaults.
            if (_simulationsLoaded)
                await RunExitStepAsync(PersistSimulationsAsync);
            await RunExitStepAsync(StopProxyAsync);
            if (_settingsLoaded)
            {
                _settings = _settings with { SimulationForm = CaptureSimulationFormSettings() };
                await RunExitStepAsync(PersistSessionTotalsAsync);
            }
            await RunExitStepAsync(StopAllSimulationsAsync);
            // Sessions kept transferring until they stopped: save the final totals.
            if (_simulationsLoaded)
                await RunExitStepAsync(PersistSimulationsAsync);
            if (_certificates is IDisposable disposableCertificates)
                disposableCertificates.Dispose();
        }
        catch (Exception exception)
        {
            Trace.TraceError($"XRatio exit cleanup failed: {exception}");
        }
        finally
        {
            Close();
            _shutdown();
        }
    }

    /// <summary>
    /// Runs one shutdown step with a deadline. A failing or slow step must not
    /// skip the next ones or leave a process that can no longer be closed.
    /// </summary>
    private static async Task RunExitStepAsync(Func<Task> step)
    {
        try
        {
            await step().WaitAsync(ExitStepTimeout);
        }
        catch (Exception exception)
        {
            Trace.TraceError($"XRatio exit step failed: {exception}");
        }
    }

    private async Task PersistSessionTotalsAsync()
    {
        if (_sessionPersisted)
            return;
        _sessionPersisted = true;
        await _settingsSaveGate.WaitAsync();
        try
        {
            var snapshots = _transformer.GetSnapshots();
            _settings = _settings with
            {
                PersistedTorrents = _transformer.GetPersistedStates()
            };
            _settings = SessionStatistics.AddSessionTotals(
                _settings,
                snapshots,
                DateTimeOffset.UtcNow - _sessionStarted);
            await _store.SaveAsync(_settings);
        }
        finally
        {
            _settingsSaveGate.Release();
        }
    }

    private async Task StartProxyAsync()
    {
        await _proxyLifecycleGate.WaitAsync();
        try
        {
            await StartProxyCoreAsync();
        }
        finally
        {
            _proxyLifecycleGate.Release();
        }
    }

    // Start and stop are serialized: stopping waits for active connections, and
    // a start during that time would leave a listener nothing references.
    private async Task StopProxyAsync()
    {
        await _proxyLifecycleGate.WaitAsync();
        try
        {
            await StopProxyCoreAsync();
        }
        finally
        {
            _proxyLifecycleGate.Release();
        }
    }

    private async Task StartProxyCoreAsync()
    {
        if (_proxy?.IsRunning == true)
            return;
        _proxy = new HttpProxyServer(
            _transformer,
            () => _settings,
            _certificates,
            isPaused: () => _paused,
            debugLogger: _debugLogger,
            isDebugLogging: () => _settings.ProxyDebugLogging);
        _proxy.Activity += OnProxyActivity;
        try
        {
            await _proxy.StartAsync();
            ClearStartupFailure();
            _toggle.Content = L("Stop");
            StyleButton(_toggle, ButtonTone.Danger, minWidth: 72);
            SetStatus(GetRunningProxyStatusText());
            UpdateOverviewMetrics();
            NotifyRuntimeStateChanged();
        }
        catch
        {
            var failedProxy = _proxy;
            _proxy = null;
            try
            {
                await failedProxy.DisposeAsync();
            }
            catch (Exception cleanupException)
            {
                AddActivity($"Proxy cleanup error: {cleanupException.Message}");
            }
            throw;
        }
    }

    private async Task StopProxyCoreAsync()
    {
        if (_proxy is null)
            return;
        _proxy.Activity -= OnProxyActivity;
        await _proxy.DisposeAsync();
        _proxy = null;
        _toggle.Content = L("Start");
        StyleButton(_toggle, ButtonTone.Primary, minWidth: 72);
        SetStatus("Proxy stopped");
        UpdateOverviewMetrics();
        NotifyRuntimeStateChanged();
    }

    private void ShowStartupFailure(Exception exception)
    {
        var detail = DescribeStartupFailure(exception, _settings.ListenPort);
        _startupFailureDetail.Text = L(detail);
        _startupFailureBanner.IsVisible = true;
        SetStatus("Interception needs attention");
        _status.Foreground = XRatioPalette.Danger;
        _statusIndicator.Background = XRatioPalette.Danger;
        _toggle.Content = L("Retry");
        AddActivity($"Startup error: {detail}", ActivityLevel.Error, "Startup");
        UpdateOverviewMetrics();
        NotifyRuntimeStateChanged();
    }

    private void NotifyRuntimeStateChanged() =>
        RuntimeStateChanged?.Invoke(IsProxyRunning, IsProxyPaused);

    private void NotifyUpdateAvailabilityChanged() =>
        UpdateAvailabilityChanged?.Invoke(IsUpdateAvailable);

    private void ClearStartupFailure()
    {
        _startupFailureBanner.IsVisible = false;
        _status.Foreground = XRatioPalette.Muted;
        _statusIndicator.Background = XRatioPalette.Positive;
    }

    private void OnProxyActivity(object? sender, ProxyEvent activity)
    {
        if (_exiting)
            return;

        _pendingProxyActivities.Enqueue(activity);
        if (Interlocked.Exchange(ref _proxyActivityDrainScheduled, 1) == 0)
            Dispatcher.UIThread.Post(DrainProxyActivities, DispatcherPriority.Background);
    }

    private void DrainProxyActivities()
    {
        try
        {
            var processed = 0;
            while (processed < ProxyActivityBatchSize && _pendingProxyActivities.TryDequeue(out var activity))
            {
                if (activity.Disposition == AnnounceDisposition.BlockedUntrustedHttps)
                    ShowHttpsBlocked(activity.Target?.Host);
                var disposition = activity.Disposition.ToString();
                AddActivity(
                    $"{disposition}: {activity.Message}",
                    activity.Disposition is AnnounceDisposition.RejectedInvalid or
                        AnnounceDisposition.BlockedUntrustedHttps
                        ? ActivityLevel.Warning
                        : ActivityLevel.Info,
                    "Proxy",
                    activity.Timestamp,
                    scrollIntoView: false);
                processed++;
            }

            if (processed > 0)
            {
                _activity.ScrollIntoView(_activity.ItemCount - 1);
                _torrentsRefreshPending = true;
                if (_tabs.SelectedIndex == 1)
                    RefreshTorrents();
                else if (_tabs.SelectedIndex == 0)
                    UpdateOverviewMetrics();
                else if (!_settings.OnboardingDismissed)
                    RefreshOnboarding();
                RequestTorrentStatePersistence();
            }
        }
        finally
        {
            Volatile.Write(ref _proxyActivityDrainScheduled, 0);
            if (!_exiting && !_pendingProxyActivities.IsEmpty &&
                Interlocked.Exchange(ref _proxyActivityDrainScheduled, 1) == 0)
                Dispatcher.UIThread.Post(DrainProxyActivities, DispatcherPriority.Background);
        }
    }

    private void RequestTorrentStatePersistence()
    {
        if (_exiting)
            return;
        Volatile.Write(ref _torrentPersistenceRequested, 1);
        if (Interlocked.CompareExchange(ref _torrentPersistenceWriterRunning, 1, 0) == 0)
            _ = RunTorrentStatePersistenceWriterAsync();
    }

    private async Task RunTorrentStatePersistenceWriterAsync()
    {
        try
        {
            do
            {
                Interlocked.Exchange(ref _torrentPersistenceRequested, 0);
                await Task.Delay(TimeSpan.FromSeconds(1));
                await PersistTorrentStatesAsync();
            }
            while (!_exiting && Volatile.Read(ref _torrentPersistenceRequested) != 0);
        }
        finally
        {
            Interlocked.Exchange(ref _torrentPersistenceWriterRunning, 0);
            if (!_exiting && Volatile.Read(ref _torrentPersistenceRequested) != 0)
                RequestTorrentStatePersistence();
        }
    }

    private async Task PersistTorrentStatesAsync()
    {
        if (_exiting)
            return;

        await _settingsSaveGate.WaitAsync();
        try
        {
            if (_exiting)
                return;

            _settings = _settings with
            {
                PersistedTorrents = _transformer.GetPersistedStates()
            };
            await _store.SaveAsync(_settings);
        }
        catch (Exception exception)
        {
            Dispatcher.UIThread.Post(() => AddActivity($"State persistence error: {exception.Message}"));
        }
        finally
        {
            _settingsSaveGate.Release();
        }
    }

    private async Task SaveSettingsAsync()
    {
        await _settingsSaveGate.WaitAsync();
        try
        {
            await _store.SaveAsync(_settings);
        }
        finally
        {
            _settingsSaveGate.Release();
        }
    }
}
