using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildPlatformTab()
    {
        _autoStart.Content = "Start automatically with the user session";
        ConfigureCheckBox(_autoStart);
        _autoStart.IsEnabled = _autostart.Capability.IsSupported;
        _showTrayIcon.Content = "Show icon in notification area";
        ConfigureCheckBox(_showTrayIcon);
        _showTrayIcon.IsEnabled = IsTrayAvailable();
        _startMinimized.Content = "Start minimized to tray";
        ConfigureCheckBox(_startMinimized);
        _startMinimized.IsEnabled = IsTrayAvailable();
        _showTrayIcon.PropertyChanged += (_, args) =>
        {
            if (args.Property != ToggleButton.IsCheckedProperty)
                return;
            _startMinimized.IsEnabled = IsTrayAvailable() && _showTrayIcon.IsChecked == true;
            if (_showTrayIcon.IsChecked != true)
                _startMinimized.IsChecked = false;
            MarkSettingsDirty();
        };
        foreach (var toggle in new[] { _autoStart, _startMinimized })
            toggle.PropertyChanged += (_, args) =>
            {
                if (args.Property == ToggleButton.IsCheckedProperty)
                    MarkSettingsDirty();
            };
        _certificateConsent.Content =
            ForPlatform(
                "I understand that XRatio will add its installation CA to my Windows user trust store.",
                "I understand that XRatio will add its installation CA to the trusted certificates of this computer.");
        ConfigureCheckBox(_certificateConsent);
        _certificateConsent.IsVisible = _certificates.Capability.IsSupported;
        _trustCertificate.Content = "Trust CA and enable";
        StyleButton(_trustCertificate, ButtonTone.Primary, 168);
        _trustCertificate.IsEnabled = false;
        _trustCertificate.Click += async (_, _) => await EnableHttpsAsync();
        _removeCertificate.Content = "Remove CA trust…";
        StyleButton(_removeCertificate, ButtonTone.Danger, 152);
        _removeCertificate.IsEnabled = _certificates.Capability.IsSupported;
        _removeCertificate.Click += async (_, _) => await DisableHttpsAsync();
        _certificateStatus.Foreground = XRatioPalette.Ink;
        _certificateStatus.FontSize = 14;
        _certificateStatus.FontWeight = FontWeight.SemiBold;
        _certificateStatus.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _certificateStatusDetail.Foreground = XRatioPalette.Muted;
        _certificateStatusDetail.FontSize = 12;
        _certificateStatusDetail.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _certificateConsent.PropertyChanged += (_, args) =>
        {
            if (args.Property == ToggleButton.IsCheckedProperty)
                _trustCertificate.IsEnabled = _certificates.Capability.IsSupported &&
                                                    _certificateConsent.IsVisible &&
                                                     _certificateConsent.IsChecked == true;
        };
        foreach (var capabilityText in new[] { _autostartCapability, _certificateCapability })
        {
            capabilityText.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
            capabilityText.Foreground = XRatioPalette.Muted;
            capabilityText.FontSize = 12;
        }
        _autostartCapability.Text = $"Autostart: {_autostart.Capability.Description}";
        _certificateCapability.Text = $"Certificates: {_certificates.Capability.Description}";
        var startup = BuildSettingsSection(
            "Startup",
            "Choose how XRatio should behave when your session begins.",
            BuildSettingsBody(
                _autostartCapability,
                _autoStart,
                _showTrayIcon,
                _startMinimized));

        var certificateActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { _trustCertificate, _removeCertificate }
        };
        var https = BuildSettingsSection(
            "HTTPS interception",
            ForPlatform(
                "Trust is explicit and scoped to the current Windows user.",
                "Trust is explicit, applies to this computer and asks for an administrator password."),
            BuildSettingsBody(
                _certificateCapability,
                _certificateStatus,
                _certificateStatusDetail,
                _certificateConsent,
                certificateActions));

        var content = new StackPanel
        {
            Margin = new Thickness(28, 24),
            Spacing = 14,
            MaxWidth = 820,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children =
            {
                BuildTabHeading("Platform", "System integrations and HTTPS trust live here."),
                startup,
                BuildPlatformSaveRow(),
                https
            }
        };
        _platformScroller.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _platformScroller.Content = content;
        return _platformScroller;
    }

    /// <summary>
    /// The startup options are part of the saved settings, so this tab needs its
    /// own save action. It mirrors the state of the one in the Settings tab.
    /// </summary>
    private Grid BuildPlatformSaveRow()
    {
        var save = CreateButton("Save changes", ButtonTone.Primary, 112);
        save.Tag = "PlatformSaveAction";
        save.IsEnabled = _settingsSaveAction.IsEnabled;
        save.Click += async (_, _) => await SaveAndApplyAsync();
        var status = new TextBlock
        {
            Text = _settingsSaveStatus.Text,
            FontSize = 12,
            Foreground = _settingsSaveStatus.Foreground,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        _settingsSaveAction.PropertyChanged += (_, args) =>
        {
            if (args.Property == IsEnabledProperty)
                save.IsEnabled = _settingsSaveAction.IsEnabled;
        };
        _settingsSaveStatus.PropertyChanged += (_, args) =>
        {
            if (args.Property == TextBlock.TextProperty)
                status.Text = _settingsSaveStatus.Text;
            else if (args.Property == TextBlock.ForegroundProperty)
                status.Foreground = _settingsSaveStatus.Foreground;
        };
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 12,
            Children = { save, Place(status, column: 1) }
        };
    }

    private async Task EnableHttpsAsync()
    {
        if (_certificateConsent.IsChecked != true)
        {
            AddActivity("HTTPS was not enabled: explicit CA trust confirmation is required.");
            return;
        }
        try
        {
            await _certificates.RequestTrustAsync();
            await RefreshCertificateStatusAsync();
            AddActivity(ForPlatform(
                "HTTPS interception enabled for the current Windows user.",
                "HTTPS interception enabled on this computer."));
        }
        catch (Exception exception)
        {
            ShowCertificateFailure($"Could not enable HTTPS: {exception.Message}");
        }
    }

    private async Task DisableHttpsAsync()
    {
        if (!await ConfirmDangerousActionAsync(
                "Remove CA trust",
                ForPlatform(
                    "Remove XRatio's CA from the current Windows user trust store? HTTPS tracker interception will stop.",
                    "Remove XRatio's CA from the trusted certificates of this computer? HTTPS tracker interception will stop."),
                "Remove trust"))
            return;
        try
        {
            await _certificates.RemoveTrustAsync();
            _certificateConsent.IsChecked = false;
            await RefreshCertificateStatusAsync();
            AddActivity(ForPlatform(
                "XRatio CA trust removed from the current Windows user.",
                "XRatio CA trust removed from this computer."));
        }
        catch (Exception exception)
        {
            ShowCertificateFailure($"Could not remove CA trust: {exception.Message}");
        }
    }

    private void ShowCertificateFailure(string message)
    {
        AddActivity(message);
        _certificateStatusDetail.Text = L(message);
    }

    private async Task RefreshCertificateStatusAsync()
    {
        if (!_certificates.Capability.IsSupported)
        {
            _certificateTrusted = false;
            _certificateStatus.Text = L("Unavailable on this platform");
            _certificateStatus.Foreground = XRatioPalette.Muted;
            _certificateStatusDetail.Text = L("XRatio cannot install or inspect a user-scoped CA here.");
            _certificateConsent.IsVisible = false;
            _trustCertificate.IsVisible = false;
            _removeCertificate.IsVisible = false;
            if (!_settings.OnboardingDismissed)
                ShowOnboarding();
            return;
        }

        var trusted = await _certificates.IsTrustedAsync();
        _certificateTrusted = trusted;
        if (trusted)
            _blockedHttpsHost = null;
        RefreshHttpsBlockedBanner();
        _certificateStatus.Text = L(trusted ? "Trusted and enabled" : "Not trusted — HTTPS interception is off");
        _certificateStatus.Foreground = trusted ? XRatioPalette.Positive : XRatioPalette.Warning;
        _certificateStatusDetail.Text = L(trusted
            ? ForPlatform(
                "The installation CA is trusted for the current Windows user, so HTTPS tracker announces can be inspected.",
                "The installation CA is trusted on this computer, so HTTPS tracker announces can be inspected.")
            : "HTTP interception still works. Trust the installation CA only if you need HTTPS tracker interception.");
        _certificateConsent.IsVisible = !trusted;
        _trustCertificate.IsVisible = !trusted;
        _trustCertificate.IsEnabled = !trusted && _certificateConsent.IsChecked == true;
        _removeCertificate.IsVisible = trusted;
        _removeCertificate.IsEnabled = trusted;
        if (_proxy?.IsRunning == true && !_paused)
            SetStatus(GetRunningProxyStatusText());
        if (!_settings.OnboardingDismissed && !_onboardingOverlay.IsVisible)
            ShowOnboarding();
    }
}
