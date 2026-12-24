using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    // XRatio can stay in the notification area for weeks. The timer runs often
    // enough to recover soon from a failed check, such as no network at sign-in.
    private static readonly TimeSpan UpdateRetryInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(6);

    private void StartUpdateChecks()
    {
        if (_settings.CheckUpdatesOnStartup)
            _ = CheckForUpdatesAsync();
        _updateTimer.Tick += (_, _) => CheckForUpdatesInBackground();
        _updateTimer.Start();
    }

    private void CheckForUpdatesInBackground()
    {
        if (ShouldCheckInBackground(
                _settings.CheckUpdatesOnStartup,
                IsUpdateAvailable,
                _lastUpdateCheck,
                DateTimeOffset.UtcNow))
            _ = CheckForUpdatesAsync(offerInstallation: false);
    }

    internal static bool ShouldCheckInBackground(
        bool enabled,
        bool updateKnown,
        DateTimeOffset? lastSuccessfulCheck,
        DateTimeOffset now) =>
        enabled && !updateKnown &&
        (lastSuccessfulCheck is not { } last || now - last >= UpdateCheckInterval);

    /// <param name="offerInstallation">
    /// False while the user works: the badge appears, without opening a dialog.
    /// </param>
    private async Task CheckForUpdatesAsync(bool offerInstallation = true)
    {
        if (!await _updateCheckGate.WaitAsync(0))
            return;

        try
        {
            _updateStatus.Text = L("Checking for updates…");
            _updateStatus.Foreground = XRatioPalette.Muted;
            _checkUpdates.IsEnabled = false;
            _downloadUpdate.IsVisible = false;
            _updateIndicator.IsVisible = false;
            _latestReleaseUri = null;
            _latestDownloadUri = null;
            _latestUpdate = null;
            NotifyUpdateAvailabilityChanged();

            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(9));
            var result = await UpdateChecker.CheckAsync(AppVersion.Current, cancellation.Token);
            if (_exiting)
                return;

            if (result.Error is not null)
            {
                _updateStatus.Text = L("Unable to check for updates");
                _updateStatus.Foreground = XRatioPalette.Warning;
                return;
            }

            _lastUpdateCheck = DateTimeOffset.UtcNow;
            if (result.IsUpdateAvailable && result.LatestVersion is not null)
            {
                _latestUpdate = result;
                NotifyUpdateAvailabilityChanged();
                _latestReleaseUri = result.ReleaseUri;
                // Prefer the single-file Windows executable so the compact
                // action downloads exactly what users need to launch XRatio.
                _latestDownloadUri = result.ExecutableDownloadUri ?? result.DownloadUri;
                _updateStatus.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    L("Update available: {0}"),
                    $"v{result.LatestVersion}");
                _updateStatus.Foreground = XRatioPalette.Accent;
                _downloadUpdate.Content = L("Download update");
                _downloadUpdate.IsVisible = _latestDownloadUri is not null || _latestReleaseUri is not null;
                _downloadUpdate.IsEnabled = true;
                _updateIndicator.IsVisible = _downloadUpdate.IsVisible;
                _updateIndicator.IsEnabled = true;
                _updateIndicatorPointerOver = false;
                _updateIndicatorFocused = false;
                RefreshUpdateIndicatorState();
                if (_latestReleaseUri is not null)
                    ToolTip.SetTip(_updateStatus, _latestReleaseUri.ToString());

                var executablePath = UpdateInstaller.GetCurrentExecutablePath();
                if (offerInstallation &&
                    result.ExecutableDownloadUri is not null &&
                    result.ExecutableChecksumUri is not null &&
                    UpdateInstaller.CanAutoUpdate(executablePath) &&
                    IsVisible)
                {
                    // A dialog cannot be owned by a window hidden in the tray.
                    // The update badge stays available until it is opened.
                    await InstallLatestUpdateAsync();
                }
            }
            else
            {
                _latestUpdate = null;
                NotifyUpdateAvailabilityChanged();
                _updateStatus.Text = L("You are up to date");
                _updateStatus.Foreground = XRatioPalette.Positive;
                _downloadUpdate.IsVisible = false;
                _updateIndicator.IsVisible = false;
                ToolTip.SetTip(_updateStatus, null);
            }
        }
        catch (Exception) when (!_exiting)
        {
            _latestUpdate = null;
            NotifyUpdateAvailabilityChanged();
            _updateStatus.Text = L("Unable to check for updates");
            _updateStatus.Foreground = XRatioPalette.Warning;
            _downloadUpdate.IsVisible = false;
            _updateIndicator.IsVisible = false;
        }
        finally
        {
            if (!_exiting)
            {
                _checkUpdates.IsEnabled = true;
                _checkUpdates.Content = L("Check for updates");
            }
            _updateCheckGate.Release();
        }
    }

    private async Task InstallLatestUpdateAsync()
    {
        if (_updateInstallInProgress || _exiting ||
            _latestUpdate is not { IsUpdateAvailable: true } update)
            return;

        var executablePath = UpdateInstaller.GetCurrentExecutablePath();
        if (!UpdateInstaller.CanAutoUpdate(executablePath))
        {
            await OpenLatestReleaseAsync();
            return;
        }

        if (update.ExecutableDownloadUri is null || update.ExecutableChecksumUri is null)
        {
            _updateStatus.Text = L("Automatic update is unavailable for this release");
            _updateStatus.Foreground = XRatioPalette.Warning;
            return;
        }

        if (!await ConfirmDangerousActionAsync(
                "Install update",
                "This will download and install the verified Windows update, then restart XRatio.",
                "Install update"))
            return;

        _updateInstallInProgress = true;
        _checkUpdates.IsEnabled = false;
        _downloadUpdate.IsEnabled = false;
        _updateIndicator.IsEnabled = false;
        _updateStatus.Text = L("Downloading update…");
        _updateStatus.Foreground = XRatioPalette.Muted;
        ToolTip.SetTip(_updateStatus, null);
        try
        {
            await UpdateInstaller.DownloadAndLaunchUpdaterAsync(
                update,
                executablePath!,
                CancellationToken.None);
            _updateStatus.Text = L("Installing update…");
            _updateStatus.Foreground = XRatioPalette.Accent;
            await PrepareForExitAsync();
        }
        catch (Exception exception) when (!_exiting)
        {
            _updateStatus.Text = L("Automatic update failed");
            _updateStatus.Foreground = XRatioPalette.Warning;
            ToolTip.SetTip(_updateStatus, UiText.TranslateMessage(exception.Message, _language));
            _downloadUpdate.IsEnabled = true;
            _updateIndicator.IsEnabled = true;
        }
        finally
        {
            _updateInstallInProgress = false;
        }
    }

    private async Task OpenLatestReleaseAsync()
    {
        var uri = _latestDownloadUri ?? _latestReleaseUri;
        if (uri is null)
            return;

        if (!await ConfirmDangerousActionAsync(
                "Open update in browser",
                "This will open the verified update download in your default browser.",
                "Open browser",
                browserAction: true))
            return;

        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is null || !await launcher.LaunchUriAsync(uri))
            {
                _updateStatus.Text = L("Could not open update download");
                _updateStatus.Foreground = XRatioPalette.Warning;
            }
        }
        catch (Exception) when (!_exiting)
        {
            _updateStatus.Text = L("Could not open update download");
            _updateStatus.Foreground = XRatioPalette.Warning;
        }
    }

    private void RefreshUpdateIndicatorState()
    {
        var expanded = _updateIndicatorPointerOver || _updateIndicatorFocused;
        var expandedWidth = ResolveUpdateIndicatorExpandedWidth(_updateIndicatorLabel.Text);
        _updateIndicatorLabel.MaxWidth = expandedWidth - 45;
        _updateIndicator.Width = expanded ? expandedWidth : UpdateIndicatorCollapsedWidth;
        _updateIndicator.MinWidth = UpdateIndicatorCollapsedWidth;
        _updateIndicator.Padding = expanded
            ? new Thickness(10, 0, 12, 0)
            : new Thickness(0);
        _updateIndicator.Background = expanded
            ? XRatioPalette.Accent
            : Brushes.Transparent;
        _updateIndicator.BorderBrush = XRatioPalette.Accent;
        _updateIndicator.BorderThickness = expanded
            ? new Thickness(1)
            : new Thickness(2);
        _updateIndicator.CornerRadius = new CornerRadius(18);
        _updateIndicator.Foreground = expanded
            ? XRatioPalette.OnAccent
            : XRatioPalette.Accent;
        _updateIndicatorIcon.Foreground = _updateIndicator.Foreground;
        _updateIndicatorLabel.Foreground = _updateIndicator.Foreground;
        _updateIndicatorLabel.IsVisible = expanded;
    }

    internal static double ResolveUpdateIndicatorExpandedWidth(string? label)
    {
        var text = label?.Trim() ?? string.Empty;
        // Keep the compact action predictable before Avalonia has measured the
        // visual tree. The estimate is deliberately conservative for Segoe UI
        // and caps the pill so a long translation cannot squeeze the guide row.
        var estimatedTextWidth = Math.Max(32, text.Length * 6.6);
        var contentWidth = 17 + 6 + estimatedTextWidth + 22;
        return Math.Clamp(
            Math.Ceiling(contentWidth),
            UpdateIndicatorMinExpandedWidth,
            UpdateIndicatorMaxExpandedWidth);
    }

    private static void ConfigureUpdateIndicator(Button button)
    {
        button.Classes.Add("update-action");
        // Fluent's default Button template paints its own pointer-over layer,
        // which can replace the accent brush with the platform gray. Keep
        // this compact action on the same brush-driven template as the other
        // custom action controls so the hover color is deterministic.
        button.Template = new FuncControlTemplate<Button>((updateButton, _) => new Border
        {
            [!Border.BackgroundProperty] = updateButton[!Button.BackgroundProperty],
            [!Border.BorderBrushProperty] = updateButton[!Button.BorderBrushProperty],
            [!Border.BorderThicknessProperty] = updateButton[!Button.BorderThicknessProperty],
            [!Border.CornerRadiusProperty] = updateButton[!Button.CornerRadiusProperty],
            [!Border.PaddingProperty] = updateButton[!Button.PaddingProperty],
            Child = new ContentPresenter
            {
                [!ContentPresenter.ContentProperty] = updateButton[!Button.ContentProperty],
                [!ContentPresenter.HorizontalContentAlignmentProperty] =
                    updateButton[!Button.HorizontalContentAlignmentProperty],
                [!ContentPresenter.VerticalContentAlignmentProperty] =
                    updateButton[!Button.VerticalContentAlignmentProperty]
            }
        });
        button.Background = Brushes.Transparent;
        button.BorderBrush = XRatioPalette.Accent;
        button.BorderThickness = new Thickness(2);
        button.CornerRadius = new CornerRadius(18);
        button.Foreground = XRatioPalette.Accent;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        button.Width = UpdateIndicatorCollapsedWidth;
        button.MinWidth = UpdateIndicatorCollapsedWidth;
        button.Height = 44;
        button.MinHeight = 44;
        button.Margin = new Thickness(0, 2, 0, 2);
        button.Padding = new Thickness(0);
        button.Cursor = new Cursor(StandardCursorType.Arrow);
        button.HorizontalAlignment = HorizontalAlignment.Right;
        button.ClipToBounds = true;
        button.Transitions = new Avalonia.Animation.Transitions();
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("update-action").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.Accent),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.OnAccent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("update-action").Class(":pressed"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.Accent),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.OnAccent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("update-action").Class(":focus-visible"))
        {
            Setters =
            {
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.BackgroundProperty, XRatioPalette.Accent),
                new Setter(Button.ForegroundProperty, XRatioPalette.OnAccent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
    }
}
