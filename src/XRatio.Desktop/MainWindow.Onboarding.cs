using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    // Reference-led overlay: one quiet surface, one concrete example, and a
    // single primary action. The previous implementation nested a second card
    // inside the dialog, which made the tour feel like a settings form.
    private Control BuildOnboardingOverlayReference()
    {
        _onboardingOverlay.Tag = "OnboardingOverlay";
        _onboardingOverlay.IsVisible = false;
        _onboardingOverlay.HorizontalAlignment = HorizontalAlignment.Stretch;
        _onboardingOverlay.VerticalAlignment = VerticalAlignment.Stretch;
        _onboardingOverlay.Background = Brushes.Transparent;

        _onboardingClose.Tag = "OnboardingClose";
        _onboardingClose.Content = BuildCloseGlyph(CloseGlyphSize);
        ConfigureGuideButton(_onboardingClose);
        _onboardingClose.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        _onboardingClose.FontSize = 13;
        _onboardingClose.Foreground = XRatioPalette.ReferenceMuted;
        _onboardingClose.Click += async (_, _) => await DismissOnboardingAsync();

        // The modal follows the assistant-ui card: the step title is the only
        // visible heading. Keep the legacy title copy hidden for automation
        // and localization compatibility so it cannot create a duplicate
        // heading in the card.
        _onboardingTitle.Text = "Quick setup";
        _onboardingTitle.FontSize = 15;
        _onboardingTitle.FontWeight = FontWeight.SemiBold;
        _onboardingTitle.Foreground = XRatioPalette.ReferenceText;
        _onboardingTitle.VerticalAlignment = VerticalAlignment.Center;
        _onboardingTitle.IsVisible = false;

        // Keep the legacy copy available to localization/tests, but do not put
        // a second paragraph in the focused card.
        _onboardingIntro.Text = "Quick setup";
        _onboardingIntro.IsVisible = false;

        _onboardingStepCounter.FontSize = 10.5;
        _onboardingStepCounter.FontWeight = FontWeight.SemiBold;
        _onboardingStepCounter.Foreground = XRatioPalette.ReferenceMuted;
        _onboardingStepCounter.VerticalAlignment = VerticalAlignment.Center;
        _onboardingStepStatusIcon.FontSize = 12;
        _onboardingStepStatusIcon.FontWeight = FontWeight.Bold;
        _onboardingStepStatusIcon.VerticalAlignment = VerticalAlignment.Center;
        _onboardingStepStatusIcon.IsVisible = false;
        _onboardingStepStatus.FontSize = 10.5;
        _onboardingStepStatus.FontWeight = FontWeight.SemiBold;
        _onboardingStepStatus.VerticalAlignment = VerticalAlignment.Center;
        _onboardingStepStatus.IsVisible = false;

        _onboardingDots.Orientation = Orientation.Horizontal;
        _onboardingDots.Spacing = 5;
        _onboardingDots.HorizontalAlignment = HorizontalAlignment.Center;
        _onboardingDots.VerticalAlignment = VerticalAlignment.Center;
        _onboardingDots.Children.Clear();
        for (var index = 0; index < OnboardingSteps.Count; index++)
        {
            _onboardingDots.Children.Add(new Border
            {
                Tag = index,
                Width = 5,
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Background = XRatioPalette.ReferenceBorder,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        _onboardingStepTitle.FontSize = 16;
        _onboardingStepTitle.FontWeight = FontWeight.SemiBold;
        _onboardingStepTitle.Foreground = XRatioPalette.ReferenceText;
        _onboardingStepTitle.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _onboardingStepDescription.FontSize = 12.5;
        _onboardingStepDescription.Foreground = XRatioPalette.ReferenceMuted;
        _onboardingStepDescription.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _onboardingStepDetail.FontSize = 12;
        _onboardingStepDetail.Foreground = XRatioPalette.ReferenceMuted;
        _onboardingStepDetail.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        var stepHeader = new StackPanel
        {
            Spacing = 6,
            Children = { _onboardingStepTitle, _onboardingStepDescription }
        };

        _onboardingAction.Tag = "OnboardingAction";
        StyleButton(_onboardingAction, ButtonTone.Secondary, 0);
        _onboardingAction.MinHeight = 36;
        _onboardingAction.HorizontalAlignment = HorizontalAlignment.Stretch;
        _onboardingAction.HorizontalContentAlignment = HorizontalAlignment.Left;
        _onboardingAction.Padding = new Thickness(11, 6);
        _onboardingAction.CornerRadius = new CornerRadius(10);
        _onboardingAction.Background = XRatioPalette.ReferenceField;
        _onboardingAction.BorderBrush = XRatioPalette.ReferenceBorder;
        _onboardingAction.BorderThickness = new Thickness(1);
        _onboardingAction.Foreground = XRatioPalette.ReferenceText;
        _onboardingAction.Click += async (_, _) => await RunOnboardingActionAsync();

        _onboardingMarkDone.Tag = "OnboardingMarkDone";
        _onboardingMarkDone.Content = "✓";
        StyleButton(_onboardingMarkDone, ButtonTone.Quiet, 34);
        _onboardingMarkDone.Width = 34;
        _onboardingMarkDone.MinWidth = 34;
        _onboardingMarkDone.Height = 34;
        _onboardingMarkDone.MinHeight = 36;
        _onboardingMarkDone.Padding = new Thickness(0);
        _onboardingMarkDone.CornerRadius = new CornerRadius(17);
        _onboardingMarkDone.Background = XRatioPalette.ReferenceField;
        _onboardingMarkDone.BorderBrush = XRatioPalette.ReferenceBorder;
        _onboardingMarkDone.BorderThickness = new Thickness(1);
        _onboardingMarkDone.Foreground = XRatioPalette.ReferenceMuted;
        ToolTip.SetTip(_onboardingMarkDone, L("Mark as done"));
        _onboardingMarkDone.Click += async (_, _) => await MarkCurrentOnboardingStepAsync();

        var actionRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 7,
            Children = { _onboardingAction, Place(_onboardingMarkDone, column: 1) }
        };

        _onboardingPrevious.Tag = "OnboardingPrevious";
        _onboardingPrevious.Content = "←";
        StyleButton(_onboardingPrevious, ButtonTone.Quiet, 30);
        _onboardingPrevious.Width = 30;
        _onboardingPrevious.MinWidth = 30;
        _onboardingPrevious.Height = 30;
        _onboardingPrevious.MinHeight = 36;
        _onboardingPrevious.Padding = new Thickness(0);
        _onboardingPrevious.CornerRadius = new CornerRadius(15);
        _onboardingPrevious.Background = XRatioPalette.ReferenceField;
        _onboardingPrevious.BorderBrush = XRatioPalette.ReferenceBorder;
        _onboardingPrevious.BorderThickness = new Thickness(1);
        _onboardingPrevious.Foreground = XRatioPalette.ReferenceText;
        _onboardingPrevious.Classes.Add("reference-pager");
        _onboardingPrevious.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("reference-pager").Class(":disabled"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.ReferenceField),
                new Setter(Button.BorderBrushProperty, XRatioPalette.ReferenceBorder),
                new Setter(Button.ForegroundProperty, XRatioPalette.ReferenceSubtle),
                new Setter(Button.OpacityProperty, 0.58)
            }
        });
        _onboardingPrevious.Click += (_, _) =>
        {
            if (_onboardingStepIndex <= 0)
                return;
            _onboardingStepIndex--;
            RefreshOnboarding();
        };

        _onboardingNext.Tag = "OnboardingNext";
        _onboardingNext.Content = "→";
        StyleButton(_onboardingNext, ButtonTone.Quiet, 30);
        _onboardingNext.Width = 30;
        _onboardingNext.MinWidth = 30;
        _onboardingNext.Height = 30;
        _onboardingNext.MinHeight = 36;
        _onboardingNext.Padding = new Thickness(0);
        _onboardingNext.CornerRadius = new CornerRadius(15);
        _onboardingNext.Background = XRatioPalette.ReferenceField;
        _onboardingNext.BorderBrush = XRatioPalette.ReferenceBorder;
        _onboardingNext.BorderThickness = new Thickness(1);
        _onboardingNext.Foreground = XRatioPalette.ReferenceText;
        _onboardingNext.Click += async (_, _) => await MoveToNextOnboardingStepAsync();

        var status = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _onboardingStepStatusIcon, _onboardingStepStatus }
        };

        var progress = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            Children =
            {
                _onboardingStepCounter,
                Place(status, column: 2)
            }
        };

        var footer = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 8,
            Margin = new Thickness(0, 2, 0, 0),
            Children =
            {
                _onboardingPrevious,
                Place(_onboardingDots, column: 1),
                Place(_onboardingNext, column: 2)
            }
        };

        var cardContent = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        Place(_onboardingClose, column: 1)
                    }
                },
                new StackPanel
                {
                    IsVisible = false,
                    Children = { _onboardingTitle, _onboardingIntro }
                },
                progress,
                stepHeader,
                actionRow,
                footer
            }
        };

        var card = new Border
        {
            Tag = "OnboardingCard",
            Width = 384,
            MinWidth = 320,
            MaxWidth = 384,
            MaxHeight = 430,
            Margin = new Thickness(16),
            Padding = new Thickness(20),
            Background = XRatioPalette.ReferenceSurface,
            BorderBrush = XRatioPalette.ReferenceBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = cardContent
            }
        };

        _onboardingOverlay.Child = new Grid
        {
            Children =
            {
                new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(172, 8, 14, 24)),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                },
                card
            }
        };
        _onboardingBuilt = true;
        RefreshOnboarding();
        return _onboardingOverlay;
    }

    private void RefreshOnboarding()
    {
        if (!_onboardingBuilt || OnboardingSteps.Count == 0)
            return;

        var onboardingVisible = !_settingsLoaded || !_settings.OnboardingDismissed;
        _onboardingNavigationGroup.IsVisible = onboardingVisible;
        _overviewOnboardingCard.IsVisible = onboardingVisible;
        // The Settings tab remains visible even when the tour is dismissed.
        // Refresh its replay status before the hidden-surface fast path so the
        // button cannot stay disabled with the initial loading label forever.
        UpdateOnboardingSettingsStatus();
        if (!onboardingVisible)
        {
            _onboardingOverlay.IsVisible = false;
            _interceptionOnboardingCoachmark.IsVisible = false;
            _simulationOnboardingCoachmark.IsVisible = false;
            // Once onboarding is dismissed there is no visible onboarding
            // surface to update on every tracker event. The next explicit
            // replay calls RefreshOnboarding again after making the surfaces
            // visible, so skip the expensive tree-wide state pass here.
            return;
        }

        _onboardingStepIndex = Math.Clamp(_onboardingStepIndex, 0, OnboardingSteps.Count - 1);
        var step = OnboardingSteps[_onboardingStepIndex];
        var complete = IsOnboardingStepComplete(step);
        _onboardingStepCounter.Text = $"{_onboardingStepIndex + 1} {L("of")} {OnboardingSteps.Count}";
        _onboardingStepStatusIcon.Text = complete ? "✓" : "○";
        _onboardingStepStatusIcon.Foreground = complete ? XRatioPalette.Positive : XRatioPalette.Subtle;
        _onboardingStepStatusIcon.IsVisible = false;
        _onboardingStepStatus.Text = L(complete ? "Completed" : step.Optional ? "Optional" : "To do");
        _onboardingStepStatus.Foreground = complete ? XRatioPalette.Positive : XRatioPalette.Muted;
        _onboardingStepStatus.IsVisible = false;
        var description = step.Description;
        var detailText = SidebarOnboardingDetail(step);
        var actionLabel = step.ActionLabel;
        if (step.Id == OnboardingStepIds.Qbittorrent && _torrentClientDetectionComplete)
        {
            description = QbittorrentOnboardingDescription();
            detailText = QbittorrentOnboardingDetail();
            if (_detectedTorrentClient is not null)
            {
                actionLabel = "Open qBittorrent";
            }
        }
        _onboardingStepTitle.Text = L(step.Title);
        _onboardingStepDescription.Text = L(description);
        _onboardingStepDetail.Text = L(detailText);
        _onboardingAction.Content = L(actionLabel);
        _onboardingAction.IsEnabled = true;
        _onboardingMarkDone.Content = "✓";
        _onboardingMarkDone.IsVisible = !complete;
        _onboardingMarkDone.IsEnabled = !complete;
        ToolTip.SetTip(_onboardingMarkDone, L(complete ? "Completed" : "Mark as done"));
        // Keep the left arrow visible even on the first step. It is a quiet
        // affordance there (the click handler is a no-op), matching the
        // always-present navigation arrows in the reference cards.
        _onboardingPrevious.IsEnabled = true;
        _onboardingPrevious.Opacity = _onboardingStepIndex > 0 ? 1 : 0.45;
        _onboardingNext.Content = "→";
        ToolTip.SetTip(_onboardingClose, L("Close onboarding"));

        foreach (var dot in _onboardingDots.Children.OfType<Border>())
        {
            if (dot.Tag is not int dotIndex)
                continue;
            var dotComplete = IsOnboardingStepComplete(OnboardingSteps[dotIndex]);
            var active = dotIndex == _onboardingStepIndex;
            dot.Width = active ? 24 : 8;
            dot.Background = dotComplete
                ? XRatioPalette.ReferenceGreen
                : active
                    ? XRatioPalette.ReferenceMuted
                    : XRatioPalette.ReferenceBorder;
            dot.CornerRadius = new CornerRadius(active ? 4 : 4);
        }

        RefreshOnboardingChecklist();
        RefreshOverviewOnboarding();

        if (_settingsLoaded &&
            !_settings.OnboardingDismissed &&
            !_onboardingReplayActive &&
            !_onboardingAutoDismissPending &&
            OnboardingSteps.All(IsOnboardingStepComplete))
        {
            _onboardingAutoDismissPending = true;
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    await DismissOnboardingAsync();
                }
                finally
                {
                    _onboardingAutoDismissPending = false;
                }
            });
        }
    }

    private void RefreshOnboardingChecklist()
    {
        if (_onboardingSidebarDots.Children.Count != OnboardingSteps.Count ||
            _onboardingSidebarRows.Count != OnboardingSteps.Count)
            return;

        var completedCount = OnboardingSteps.Count(IsOnboardingStepComplete);
        _onboardingChecklistProgress.Text =
            $"{completedCount}/{OnboardingSteps.Count}";
        _overviewOnboardingProgress.Text = $"{completedCount}/{OnboardingSteps.Count}";
        _onboardingChecklistContainer.IsVisible = false;

        var step = OnboardingSteps[_onboardingStepIndex];
        var complete = IsOnboardingStepComplete(step);
        var description = SidebarOnboardingDescription(step);
        var detailText = SidebarOnboardingDetail(step);
        if (step.Id == OnboardingStepIds.Qbittorrent && _torrentClientDetectionComplete)
        {
            description = QbittorrentOnboardingDescription();
            detailText = QbittorrentOnboardingDetail();
        }

        _onboardingSidebarCounter.Text =
            $"{_onboardingStepIndex + 1} {L("of")} {OnboardingSteps.Count}";
        _onboardingSidebarStatusIcon.Text = complete ? "✓" : string.Empty;
        _onboardingSidebarStatusIcon.Foreground = complete ? XRatioPalette.Positive : XRatioPalette.Subtle;
        _onboardingSidebarTitle.Text = L(step.Title);
        _onboardingSidebarDescription.Text = L(description);
        _onboardingSidebarDetail.Text = L(detailText);
        _onboardingSidebarAction.Content = L(SidebarOnboardingActionLabel(step));
        _onboardingSidebarDone.Content = "✓";
        _onboardingSidebarDone.IsVisible = !complete;
        _onboardingSidebarDone.IsEnabled = !complete;
        _onboardingSidebarPrevious.IsEnabled = _onboardingStepIndex > 0;
        _onboardingSidebarNext.Content = "→";
        AutomationProperties.SetName(_onboardingSidebarClose, L("Close onboarding"));
        ToolTip.SetTip(_onboardingSidebarClose, L("Close onboarding"));
        ToolTip.SetTip(_onboardingSidebarPrevious, L("←  Back"));
        ToolTip.SetTip(_onboardingSidebarNext, L("Next step  →"));
        ToolTip.SetTip(_onboardingSidebarDone, L(complete ? "Completed" : "Mark as done"));
        ToolTip.SetTip(
            _onboardingSidebarAction,
            $"{L(step.Title)}: {L(description)}");

        foreach (var dot in _onboardingSidebarDots.Children.OfType<Border>())
        {
            if (dot.Tag is not int dotIndex)
                continue;
            var dotComplete = IsOnboardingStepComplete(OnboardingSteps[dotIndex]);
            var active = dotIndex == _onboardingStepIndex;
            dot.Width = active ? 18 : 5;
            dot.Background = dotComplete
                ? XRatioPalette.Positive
                : active
                    ? XRatioPalette.Accent
                    : XRatioPalette.Border;
        }

        foreach (var row in _onboardingSidebarRows)
        {
            var rowStep = OnboardingSteps[row.StepIndex];
            var rowComplete = IsOnboardingStepComplete(rowStep);
            var rowActive = row.StepIndex == _onboardingStepIndex;
            var rowAction = SidebarOnboardingActionLabel(rowStep);

            row.Button.Background = rowActive
                ? XRatioPalette.NeutralSoft
                : XRatioPalette.Surface;
            row.Button.BorderBrush = rowActive
                ? XRatioPalette.Accent
                : XRatioPalette.Border;
            row.Button.BorderThickness = new Thickness(1);
            row.Status.Text = rowComplete
                ? "✓"
                : (row.StepIndex + 1).ToString(CultureInfo.InvariantCulture);
            row.Status.Foreground = rowComplete
                ? XRatioPalette.OnAccent
                : rowActive
                    ? XRatioPalette.Accent
                    : XRatioPalette.Muted;
            row.StatusBadge.Background = rowComplete
                ? XRatioPalette.Positive
                : rowActive
                    ? XRatioPalette.AccentSoft
                    : XRatioPalette.Surface;
            row.StatusBadge.BorderBrush = rowComplete
                ? XRatioPalette.Positive
                : rowActive
                    ? XRatioPalette.Accent
                    : XRatioPalette.Border;
            row.Title.Foreground = XRatioPalette.Ink;
            row.Meta.Text = L(rowComplete ? OnboardingCompletionLabel(rowStep) : rowAction);
            AutomationProperties.SetName(row.Button, L(rowStep.Title));
            AutomationProperties.SetHelpText(row.Button, row.Meta.Text);
            row.Meta.Foreground = rowComplete
                ? XRatioPalette.Positive
                : rowActive
                    ? XRatioPalette.Accent
                    : XRatioPalette.Subtle;
            // Keep the action label readable without nesting a second colored
            // badge inside the capsule. Completion is already communicated by
            // the leading checkmark and the status color.
            row.MetaPill.Background = Brushes.Transparent;
            row.MetaPill.BorderBrush = Brushes.Transparent;
            row.Chevron.Foreground = rowActive ? XRatioPalette.Accent : XRatioPalette.Subtle;
            ToolTip.SetTip(
                row.Button,
                $"{L(rowStep.Title)}: {L(SidebarOnboardingDescription(rowStep))}");
        }

    }

    private void RefreshOverviewOnboarding()
    {
        if (_overviewOnboardingDots.Children.Count != OnboardingSteps.Count)
            return;

        var step = OnboardingSteps[_onboardingStepIndex];
        var complete = IsOnboardingStepComplete(step);
        var description = SidebarOnboardingDescription(step);
        if (step.Id == OnboardingStepIds.Qbittorrent && _torrentClientDetectionComplete)
            description = QbittorrentOnboardingDescription();
        var detail = SidebarOnboardingDetail(step);
        if (step.Id == OnboardingStepIds.Qbittorrent && _torrentClientDetectionComplete)
            detail = QbittorrentOnboardingDetail();

        _overviewOnboardingCounter.Text =
            $"{_onboardingStepIndex + 1} {L("of")} {OnboardingSteps.Count}";
        _overviewOnboardingStatusIcon.Text = complete ? "✓" : string.Empty;
        _overviewOnboardingStatusIcon.Foreground = complete
            ? XRatioPalette.Positive
            : XRatioPalette.Subtle;
        _overviewOnboardingTitle.Text = L(step.Title);
        _overviewOnboardingDescription.Text = L(description);
        _overviewOnboardingDetail.Text = L(detail);
        _overviewOnboardingAction.IsVisible = false;
        var showTorrentClientHelp = step.Id == OnboardingStepIds.Qbittorrent;
        _overviewTorrentClientScreenshot.IsVisible = showTorrentClientHelp;
        _overviewOtherTorrentClientsHint.IsVisible = showTorrentClientHelp;
        _overviewTorrentClientScreenshotTitle.Text = L("qBITTORRENT — PROXY SERVER (FULL VIEW)");
        _overviewOtherTorrentClientsTitle.Text = L("OTHER CLIENTS — DELUGE, TRANSMISSION, TIXATI, BIGLYBT, VUZE…");
        _overviewOtherTorrentClientsDescription.Text = string.Join(
            "\n",
            L("1. Open Settings/Preferences > Connection, Network or Proxy."),
            string.Format(
                CultureInfo.InvariantCulture,
                L("2. Select HTTP. Enter server 127.0.0.1 and port {0}."),
                _settings.ListenPort),
            L("3. Enable the proxy for tracker/BitTorrent traffic. Leave peer connections disabled when that option is separate."));
        _overviewOnboardingAction.Content = L(SidebarOnboardingActionLabel(step));
        var manualQbittorrentConfirmation = step.Id == OnboardingStepIds.Qbittorrent && !complete;
        _overviewOnboardingDone.Content = L("Mark as configured");
        _overviewOnboardingDone.IsVisible = manualQbittorrentConfirmation;
        _overviewOnboardingDone.IsEnabled = manualQbittorrentConfirmation;
        _overviewOnboardingPrevious.IsEnabled = true;
        _overviewOnboardingPrevious.Opacity = _onboardingStepIndex > 0 ? 1 : 0.45;
        _overviewOnboardingNext.Content = "→";
        AutomationProperties.SetName(_overviewOnboardingClose, L("Close onboarding"));
        ToolTip.SetTip(_overviewOnboardingClose, L("Close onboarding"));
        ToolTip.SetTip(_overviewOnboardingPrevious, L("←  Back"));
        ToolTip.SetTip(_overviewOnboardingNext, L("Next step  →"));
        ToolTip.SetTip(_overviewOnboardingDone, L(complete ? "Completed" : "Mark as done"));
        ToolTip.SetTip(
            _overviewOnboardingAction,
            $"{L(step.Title)}: {L(description)}");

        foreach (var dot in _overviewOnboardingDots.Children.OfType<Border>())
        {
            if (dot.Tag is not int dotIndex)
                continue;
            var dotComplete = IsOnboardingStepComplete(OnboardingSteps[dotIndex]);
            var active = dotIndex == _onboardingStepIndex;
            dot.Width = active ? 18 : 5;
            dot.Background = dotComplete
                ? XRatioPalette.Positive
                : active
                    ? XRatioPalette.Accent
                    : XRatioPalette.Border;
        }
    }

    private string QbittorrentOnboardingDescription() => string.Join(
        "\n",
        L("1. Open Tools > Options > Connection."),
        L("2. In Proxy Server, select Type: HTTP."),
        string.Format(
            CultureInfo.InvariantCulture,
            L("3. Enter Host: 127.0.0.1 and Port: {0}."),
            _settings.ListenPort),
        L("4. Enable “Use proxy for BitTorrent purposes”, leave peer connections disabled, then click Apply."));

    private string QbittorrentOnboardingDetail()
    {
        var detail = string.Format(
            CultureInfo.InvariantCulture,
            L("TYPE  HTTP     HOST  127.0.0.1     PORT  {0}"),
            _settings.ListenPort);
        if (!_torrentClientDetectionComplete)
            return detail;

        return detail + L(_detectedTorrentClient is not null
            ? " · qBittorrent detected"
            : " · qBittorrent not detected; use the guide");
    }

    private string SidebarOnboardingDescription(OnboardingStep step) =>
        step.Id switch
        {
            OnboardingStepIds.Qbittorrent => QbittorrentOnboardingDescription(),
            OnboardingStepIds.Https => "Optional: trust the local CA for HTTPS trackers.",
            OnboardingStepIds.Interception => "Open the live tracker view and learn what appears there.",
            OnboardingStepIds.Simulation => "Create and run an independent tracker session from a .torrent file.",
            _ => step.Description
        };

    private string SidebarOnboardingDetail(OnboardingStep step) =>
        step.Id switch
        {
            OnboardingStepIds.Qbittorrent => QbittorrentOnboardingDetail(),
            OnboardingStepIds.Https => "Platform > HTTPS interception",
            OnboardingStepIds.Interception => "Torrent · tracker · peers · counters · last announce",
            OnboardingStepIds.Simulation => "Choose file · add session · start · monitor",
            _ => step.Detail
        };

    private string SidebarOnboardingActionLabel(OnboardingStep step) =>
        step.Id switch
        {
            OnboardingStepIds.Qbittorrent =>
                _torrentClientDetectionComplete && _detectedTorrentClient is not null
                    ? "Open qBittorrent →"
                    : "Setup guide →",
            OnboardingStepIds.Https => "Platform →",
            OnboardingStepIds.Interception => "Show me how →",
            OnboardingStepIds.Simulation => "Show me how →",
            _ => step.ActionLabel
        };

    private bool IsOnboardingStepComplete(OnboardingStep step)
    {
        if (_settings.OnboardingCompletedSteps?.Contains(step.Id, StringComparer.Ordinal) == true)
            return true;

        return step.Id switch
        {
            OnboardingStepIds.Https => !_certificates.Capability.IsSupported || _certificateTrusted,
            _ => false
        };
    }

    private int FirstIncompleteOnboardingStep()
    {
        var index = OnboardingSteps
            .Select((step, itemIndex) => (step, itemIndex))
            .FirstOrDefault(item => !IsOnboardingStepComplete(item.step));
        return index.step is null ? OnboardingSteps.Count - 1 : index.itemIndex;
    }

    private void ShowOnboarding()
    {
        if (!_onboardingBuilt || !_settingsLoaded || _settings.OnboardingDismissed)
            return;

        _onboardingStepIndex = FirstIncompleteOnboardingStep();
        _onboardingOverlay.IsVisible = false;
        _onboardingNavigationGroup.IsVisible = true;
        _overviewOnboardingCard.IsVisible = true;
        RefreshOnboarding();
    }

    private Task OpenOnboardingFromNavigationAsync()
    {
        if (!_settingsLoaded)
            return Task.CompletedTask;

        // The sidebar entry is an intentional replay action. If the user closed
        // the tour earlier, clear that dismissal before showing it again.
        if (_settings.OnboardingDismissed)
            return RestoreOnboardingAsync();

        _tabs.SelectedIndex = 0;
        ShowOnboarding();
        return Task.CompletedTask;
    }

    private async Task OpenOnboardingSidebarStepAsync(int stepIndex)
    {
        if (!_settingsLoaded || OnboardingSteps.Count == 0)
            return;

        _onboardingStepIndex = Math.Clamp(stepIndex, 0, OnboardingSteps.Count - 1);
        if (_settings.OnboardingDismissed)
            await RestoreOnboardingAsync();
        if (_settings.OnboardingDismissed)
            return;

        _onboardingStepIndex = Math.Clamp(stepIndex, 0, OnboardingSteps.Count - 1);
        RefreshOnboarding();
        if (OnboardingSteps[_onboardingStepIndex].Id == OnboardingStepIds.Qbittorrent)
        {
            Dispatcher.UIThread.Post(
                _overviewTorrentClientScreenshot.BringIntoView,
                DispatcherPriority.Loaded);
        }
        await RunOnboardingActionAsync();
    }

    private async Task DismissOnboardingAsync()
    {
        if (!_settingsLoaded)
        {
            _onboardingOverlay.IsVisible = false;
            return;
        }

        var wasDirty = _settingsDirty;
        try
        {
            _settings = _settings with { OnboardingDismissed = true };
            _onboardingReplayActive = false;
            await SaveSettingsAsync();
            _onboardingOverlay.IsVisible = false;
            _onboardingNavigationGroup.IsVisible = false;
            _overviewOnboardingCard.IsVisible = false;
            if (wasDirty)
                MarkSettingsDirty();
            else
                MarkSettingsSaved();
            AddActivity("Onboarding closed.");
            RefreshOnboarding();
            UpdateOnboardingSettingsStatus();
        }
        catch (Exception exception)
        {
            _settingsSaveStatus.Text = L($"Onboarding could not be closed: {exception.Message}");
            _settingsSaveStatus.Foreground = XRatioPalette.Danger;
            AddActivity($"Onboarding close error: {exception.Message}", ActivityLevel.Error, "Settings");
        }
    }

    private async Task RestoreOnboardingAsync()
    {
        if (!_settingsLoaded)
            return;

        var wasDirty = _settingsDirty;
        try
        {
            _settings = _settings with { OnboardingDismissed = false };
            _onboardingReplayActive = true;
            await SaveSettingsAsync();
            _onboardingNavigationGroup.IsVisible = true;
            _overviewOnboardingCard.IsVisible = true;
            if (wasDirty)
                MarkSettingsDirty();
            else
                MarkSettingsSaved();
            _onboardingStepIndex = FirstIncompleteOnboardingStep();
            _tabs.SelectedIndex = 0;
            ShowOnboarding();
            AddActivity("Onboarding reopened.", ActivityLevel.Success, "Settings");
        }
        catch (Exception exception)
        {
            _onboardingSettingsStatus.Text = L($"Onboarding could not be restored: {exception.Message}");
            _onboardingSettingsStatus.Foreground = XRatioPalette.Danger;
            AddActivity($"Onboarding restore error: {exception.Message}", ActivityLevel.Error, "Settings");
        }
    }

    private async Task MarkCurrentOnboardingStepAsync()
    {
        if (!_settingsLoaded || OnboardingSteps.Count == 0)
            return;

        await MarkOnboardingStepCompleteAsync(OnboardingSteps[_onboardingStepIndex].Id);
    }

    private async Task MarkOnboardingStepCompleteAsync(string stepId)
    {
        var completed = (_settings.OnboardingCompletedSteps ?? Array.Empty<string>())
            .ToHashSet(StringComparer.Ordinal);
        if (!completed.Add(stepId))
        {
            RefreshOnboarding();
            return;
        }

        var wasDirty = _settingsDirty;
        try
        {
            _settings = _settings with { OnboardingCompletedSteps = completed.ToArray() };
            await SaveSettingsAsync();
            if (wasDirty)
                MarkSettingsDirty();
            else
                MarkSettingsSaved();
            RefreshOnboarding();
        }
        catch (Exception exception)
        {
            _settingsSaveStatus.Text = L($"Onboarding progress could not be saved: {exception.Message}");
            _settingsSaveStatus.Foreground = XRatioPalette.Danger;
            AddActivity($"Onboarding progress error: {exception.Message}", ActivityLevel.Error, "Settings");
        }
    }

    private async Task MoveToNextOnboardingStepAsync()
    {
        if (OnboardingSteps.Count == 0)
            return;

        if (_onboardingStepIndex == OnboardingSteps.Count - 1)
        {
            if (IsOnboardingStepComplete(OnboardingSteps[_onboardingStepIndex]))
                await DismissOnboardingAsync();
            else
            {
                _onboardingStepStatus.Text = L("Complete this step or use × to close.");
                _onboardingStepStatus.Foreground = XRatioPalette.Warning;
            }
            return;
        }

        _onboardingStepIndex++;
        RefreshOnboarding();
    }

    private async Task RunOnboardingActionAsync()
    {
        if (OnboardingSteps.Count == 0)
            return;

        switch (OnboardingSteps[_onboardingStepIndex].Action)
        {
            case OnboardingAction.OpenGuide:
                if (OnboardingSteps[_onboardingStepIndex].Id == OnboardingStepIds.Qbittorrent &&
                    TryOpenDetectedTorrentClient())
                    break;
                _onboardingOverlay.IsVisible = false;
                _tabs.SelectedIndex = 0;
                await ShowGuideAsync(_tabs);
                if (!_settings.OnboardingDismissed)
                    ShowOnboarding();
                break;
            case OnboardingAction.OpenPlatform:
                SelectTabAndReveal(5, _certificateStatus);
                break;
            case OnboardingAction.OpenInterception:
                SelectTabAndReveal(1, _torrents);
                ShowInterceptionOnboardingCoachmark();
                RefreshOnboarding();
                break;
            case OnboardingAction.OpenSimulation:
                SelectTabAndReveal(2, _torrentPath);
                ShowSimulationOnboardingCoachmark();
                RefreshOnboarding();
                break;
        }
    }

    private void SelectTabAndReveal(int tabIndex, Control target)
    {
        _tabs.SelectedIndex = tabIndex;
        target.BringIntoView();

        // Selection changes the content presenter synchronously, but the
        // scrollable layout may only know its final bounds on the next pass.
        // Bring the target into view again after that pass so long sections
        // (notably HTTPS in Platform) land on the relevant control reliably.
        Dispatcher.UIThread.Post(
            () =>
            {
                target.BringIntoView();
                var scroller = tabIndex switch
                {
                    4 => _settingsScroller,
                    5 => _platformScroller,
                    _ => null
                };
                if (scroller?.Content is Visual scrollContent &&
                    target.TranslatePoint(new Point(0, 0), scrollContent) is { } targetPosition)
                {
                    scroller.Offset = new Vector(
                        scroller.Offset.X,
                        Math.Max(0, targetPosition.Y - 120));
                }
                if (!_interceptionOnboardingCoachmark.IsVisible && !_simulationOnboardingCoachmark.IsVisible)
                    target.Focus();
            },
            DispatcherPriority.Loaded);
        RefreshOnboarding();
    }

    private void RefreshTorrentClientDetection()
    {
        _detectedTorrentClient = TorrentClientDetector.Find();
        _torrentClientDetectionComplete = true;
        RefreshOnboarding();
    }

    private bool TryOpenDetectedTorrentClient()
    {
        if (!_torrentClientDetectionComplete)
            RefreshTorrentClientDetection();

        if (_detectedTorrentClient is null)
            return false;

        try
        {
            if (TorrentClientDetector.TryOpen(_detectedTorrentClient))
            {
                AddActivity("qBittorrent opened from onboarding.", ActivityLevel.Success, "Onboarding");
                return true;
            }
        }
        catch (Exception exception) when (!_exiting)
        {
            AddActivity($"Could not open qBittorrent: {exception.Message}", ActivityLevel.Warning, "Onboarding");
        }

        AddActivity("Could not open qBittorrent. Use the qBittorrent guide instead.", ActivityLevel.Warning, "Onboarding");
        return false;
    }

    private void UpdateOnboardingSettingsStatus()
    {
        if (!_onboardingBuilt)
            return;

        if (!_settingsLoaded)
        {
            _onboardingSettingsStatus.Text = L("Loading onboarding…");
            _onboardingSettingsStatus.Foreground = XRatioPalette.Muted;
            _restoreOnboarding.IsEnabled = false;
            return;
        }

        _onboardingSettingsStatus.Text = L(_settings.OnboardingDismissed
            ? "Onboarding is hidden. You can show it again whenever you need it."
            : "Onboarding is available from the first run and stays here until you close it.");
        _onboardingSettingsStatus.Foreground = XRatioPalette.Muted;
        _restoreOnboarding.IsEnabled = true;
    }

    private Control BuildInterceptionOnboardingCoachmark()
    {
        _interceptionCoachmarkTitle.Text = "How to use Interception";
        _interceptionCoachmarkTitle.FontSize = 16;
        _interceptionCoachmarkTitle.FontWeight = FontWeight.SemiBold;
        _interceptionCoachmarkTitle.Foreground = XRatioPalette.Ink;

        _interceptionCoachmarkSteps.Text =
            "1  Start or refresh a torrent in your client.\n" +
            "2  Its tracker announce appears in this list automatically.\n" +
            "3  Select a row to read the tracker, peers and transfer counters.\n" +
            "4  Right-click a row to copy its info hash or reset its statistics.";
        _interceptionCoachmarkSteps.FontSize = 12.5;
        _interceptionCoachmarkSteps.LineHeight = 21;
        _interceptionCoachmarkSteps.Foreground = XRatioPalette.Ink;
        _interceptionCoachmarkSteps.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        _interceptionCoachmarkTroubleshooting.Text =
            "Nothing appears? Check that your torrent client uses XRatio’s HTTP proxy and that the header says Active.";
        _interceptionCoachmarkTroubleshooting.FontSize = 11.5;
        _interceptionCoachmarkTroubleshooting.Foreground = XRatioPalette.Muted;
        _interceptionCoachmarkTroubleshooting.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        _interceptionCoachmarkClose.Tag = "InterceptionCoachmarkClose";
        _interceptionCoachmarkClose.Content = BuildCloseGlyph(CloseGlyphSize);
        _interceptionCoachmarkClose.Template = new FuncControlTemplate<Button>((button, _) => new ContentPresenter
        {
            Content = button.Content,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        });
        _interceptionCoachmarkClose.Width = CloseButtonSize;
        _interceptionCoachmarkClose.MinWidth = CloseButtonSize;
        _interceptionCoachmarkClose.Height = CloseButtonSize;
        _interceptionCoachmarkClose.MinHeight = CloseButtonSize;
        _interceptionCoachmarkClose.Padding = new Thickness(0);
        _interceptionCoachmarkClose.Background = Brushes.Transparent;
        _interceptionCoachmarkClose.BorderThickness = new Thickness(0);
        _interceptionCoachmarkClose.HorizontalAlignment = HorizontalAlignment.Right;
        _interceptionCoachmarkClose.VerticalAlignment = VerticalAlignment.Top;
        _interceptionCoachmarkClose.Click += (_, _) =>
            _interceptionOnboardingCoachmark.IsVisible = false;

        _interceptionCoachmarkDone.Tag = "InterceptionCoachmarkDone";
        _interceptionCoachmarkDone.Content = "Got it";
        StyleButton(_interceptionCoachmarkDone, ButtonTone.Primary, minWidth: 106);
        _interceptionCoachmarkDone.CornerRadius = new CornerRadius(18);
        _interceptionCoachmarkDone.HorizontalAlignment = HorizontalAlignment.Right;
        _interceptionCoachmarkDone.Click += async (_, _) =>
        {
            _interceptionOnboardingCoachmark.IsVisible = false;
            await MarkOnboardingStepCompleteAsync(OnboardingStepIds.Interception);
            _onboardingStepIndex = OnboardingSteps
                .Select((step, index) => (step, index))
                .First(item => item.step.Id == OnboardingStepIds.Simulation)
                .index;
            SelectTabAndReveal(2, _torrentPath);
            ShowSimulationOnboardingCoachmark();
            RefreshOnboarding();
        };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            Children =
            {
                _interceptionCoachmarkTitle,
                Place(_interceptionCoachmarkClose, column: 1)
            }
        };

        _interceptionOnboardingCoachmark.Tag = "InterceptionOnboardingCoachmark";
        _interceptionOnboardingCoachmark.Width = 392;
        _interceptionOnboardingCoachmark.HorizontalAlignment = HorizontalAlignment.Right;
        _interceptionOnboardingCoachmark.VerticalAlignment = VerticalAlignment.Top;
        _interceptionOnboardingCoachmark.Margin = new Thickness(0, 86, 24, 0);
        _interceptionOnboardingCoachmark.Background = XRatioPalette.Surface;
        _interceptionOnboardingCoachmark.BorderBrush = XRatioPalette.Border;
        _interceptionOnboardingCoachmark.BorderThickness = new Thickness(1);
        _interceptionOnboardingCoachmark.CornerRadius = new CornerRadius(18);
        _interceptionOnboardingCoachmark.IsVisible = false;
        _interceptionOnboardingCoachmark.Padding = new Thickness(20, 18);
        _interceptionOnboardingCoachmark.Child = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                header,
                new Border
                {
                    BorderBrush = XRatioPalette.Border,
                    BorderThickness = new Thickness(0, 1, 0, 0)
                },
                _interceptionCoachmarkSteps,
                _interceptionCoachmarkTroubleshooting,
                _interceptionCoachmarkDone
            }
        };

        ConfigureGuideAccessibility(_interceptionOnboardingCoachmark, _interceptionCoachmarkTitle, _interceptionCoachmarkClose, _interceptionCoachmarkDone);
        return _interceptionOnboardingCoachmark;
    }

    private void ShowInterceptionOnboardingCoachmark()
    {
        if (_settings.OnboardingDismissed)
            return;

        _interceptionCoachmarkTitle.Text = L("How to use Interception");
        _interceptionCoachmarkSteps.Text = string.Join(
            "\n",
            L("1  Start or refresh a torrent in your client."),
            L("2  Its tracker announce appears in this list automatically."),
            L("3  Select a row to read the tracker, peers and transfer counters."),
            L("4  Right-click a row to copy its info hash or reset its statistics."));
        _interceptionCoachmarkTroubleshooting.Text = string.Format(
            CultureInfo.InvariantCulture,
            L("Nothing appears? Check HTTP proxy 127.0.0.1:{0} in your client and that the header says Active."),
            _settings.ListenPort);
        _interceptionCoachmarkDone.Content = L("Got it");

        _interceptionOnboardingCoachmark.IsVisible = true;
        Dispatcher.UIThread.Post(() => _interceptionCoachmarkDone.Focus(), DispatcherPriority.Loaded);
    }

    private Control BuildSimulationOnboardingCoachmark()
    {
        _simulationCoachmarkTitle.Text = "How to use Simulation";
        _simulationCoachmarkTitle.FontSize = 16;
        _simulationCoachmarkTitle.FontWeight = FontWeight.SemiBold;
        _simulationCoachmarkTitle.Foreground = XRatioPalette.Ink;

        _simulationCoachmarkSteps.Text =
            "1  Choose a .torrent file and check the detected tracker.\n" +
            "2  Set the client profile, ratios and transfer speeds.\n" +
            "3  Click Add session, select it in the list, then press Start.\n" +
            "4  Use Manual update while it runs; press Stop when finished.";
        _simulationCoachmarkSteps.FontSize = 12.5;
        _simulationCoachmarkSteps.LineHeight = 21;
        _simulationCoachmarkSteps.Foreground = XRatioPalette.Ink;
        _simulationCoachmarkSteps.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        _simulationCoachmarkTroubleshooting.Text =
            "Adding only saves the session. The tracker is contacted when you press Start.";
        _simulationCoachmarkTroubleshooting.FontSize = 11.5;
        _simulationCoachmarkTroubleshooting.Foreground = XRatioPalette.Muted;
        _simulationCoachmarkTroubleshooting.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        _simulationCoachmarkClose.Tag = "SimulationCoachmarkClose";
        _simulationCoachmarkClose.Content = BuildCloseGlyph(CloseGlyphSize);
        _simulationCoachmarkClose.Template = new FuncControlTemplate<Button>((button, _) => new ContentPresenter
        {
            Content = button.Content,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        });
        _simulationCoachmarkClose.Width = CloseButtonSize;
        _simulationCoachmarkClose.MinWidth = CloseButtonSize;
        _simulationCoachmarkClose.Height = CloseButtonSize;
        _simulationCoachmarkClose.MinHeight = CloseButtonSize;
        _simulationCoachmarkClose.Padding = new Thickness(0);
        _simulationCoachmarkClose.Background = Brushes.Transparent;
        _simulationCoachmarkClose.BorderThickness = new Thickness(0);
        _simulationCoachmarkClose.HorizontalAlignment = HorizontalAlignment.Right;
        _simulationCoachmarkClose.VerticalAlignment = VerticalAlignment.Top;
        _simulationCoachmarkClose.Click += (_, _) =>
            _simulationOnboardingCoachmark.IsVisible = false;

        _simulationCoachmarkDone.Tag = "SimulationCoachmarkDone";
        _simulationCoachmarkDone.Content = "Got it";
        StyleButton(_simulationCoachmarkDone, ButtonTone.Primary, minWidth: 106);
        _simulationCoachmarkDone.CornerRadius = new CornerRadius(18);
        _simulationCoachmarkDone.HorizontalAlignment = HorizontalAlignment.Right;
        _simulationCoachmarkDone.Click += async (_, _) =>
        {
            _simulationOnboardingCoachmark.IsVisible = false;
            await MarkOnboardingStepCompleteAsync(OnboardingStepIds.Simulation);
        };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            Children =
            {
                _simulationCoachmarkTitle,
                Place(_simulationCoachmarkClose, column: 1)
            }
        };

        _simulationOnboardingCoachmark.Tag = "SimulationOnboardingCoachmark";
        _simulationOnboardingCoachmark.Width = 392;
        _simulationOnboardingCoachmark.HorizontalAlignment = HorizontalAlignment.Right;
        _simulationOnboardingCoachmark.VerticalAlignment = VerticalAlignment.Top;
        _simulationOnboardingCoachmark.Margin = new Thickness(0, 86, 24, 0);
        _simulationOnboardingCoachmark.Padding = new Thickness(20, 18);
        _simulationOnboardingCoachmark.Background = XRatioPalette.Surface;
        _simulationOnboardingCoachmark.BorderBrush = XRatioPalette.Border;
        _simulationOnboardingCoachmark.BorderThickness = new Thickness(1);
        _simulationOnboardingCoachmark.CornerRadius = new CornerRadius(18);
        _simulationOnboardingCoachmark.IsVisible = false;
        _simulationOnboardingCoachmark.Child = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                header,
                new Border
                {
                    BorderBrush = XRatioPalette.Border,
                    BorderThickness = new Thickness(0, 1, 0, 0)
                },
                _simulationCoachmarkSteps,
                _simulationCoachmarkTroubleshooting,
                _simulationCoachmarkDone
            }
        };

        ConfigureGuideAccessibility(_simulationOnboardingCoachmark, _simulationCoachmarkTitle, _simulationCoachmarkClose, _simulationCoachmarkDone);
        return _simulationOnboardingCoachmark;
    }

    private void ShowSimulationOnboardingCoachmark()
    {
        if (_settings.OnboardingDismissed)
            return;

        _simulationCoachmarkTitle.Text = L("How to use Simulation");
        _simulationCoachmarkSteps.Text = string.Join(
            "\n",
            L("1  Choose a .torrent file and check the detected tracker."),
            L("2  Set the client profile, ratios and transfer speeds."),
            L("3  Click Add session, select it in the list, then press Start."),
            L("4  Use Manual update while it runs; press Stop when finished."));
        _simulationCoachmarkTroubleshooting.Text = L(
            "Adding only saves the session. The tracker is contacted when you press Start.");
        _simulationCoachmarkDone.Content = L("Got it");

        _simulationOnboardingCoachmark.IsVisible = true;
        Dispatcher.UIThread.Post(() => _simulationCoachmarkDone.Focus(), DispatcherPriority.Loaded);
    }

    // The sidebar is the persistent checklist. It uses the compact List variant
    // of Task Rows: one shared surface, fine separators, and a single selected
    // row instead of five competing capsule cards.
    private Control BuildOnboardingSidebarCapsules()
    {
        _onboardingSidebarRows.Clear();

        _onboardingSidebarCounter.FontSize = 10;
        _onboardingSidebarCounter.FontWeight = FontWeight.SemiBold;
        _onboardingSidebarCounter.Foreground = XRatioPalette.Subtle;
        _onboardingSidebarTitle.FontSize = 11;
        _onboardingSidebarTitle.Foreground = XRatioPalette.Ink;
        _onboardingSidebarDescription.FontSize = 10;
        _onboardingSidebarDetail.FontSize = 10;

        _onboardingSidebarDots.Orientation = Orientation.Horizontal;
        _onboardingSidebarDots.Spacing = 4;
        _onboardingSidebarDots.HorizontalAlignment = HorizontalAlignment.Center;
        _onboardingSidebarDots.VerticalAlignment = VerticalAlignment.Center;
        _onboardingSidebarDots.Children.Clear();
        for (var index = 0; index < OnboardingSteps.Count; index++)
        {
            _onboardingSidebarDots.Children.Add(new Border
            {
                Tag = index,
                Width = 5,
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Background = XRatioPalette.Border,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var rows = new StackPanel
        {
            Tag = "OnboardingSidebarCapsules",
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        for (var index = 0; index < OnboardingSteps.Count; index++)
        {
            var stepIndex = index;
            var step = OnboardingSteps[index];
            var status = new TextBlock
            {
                Text = (index + 1).ToString(CultureInfo.InvariantCulture),
                FontSize = 10,
                FontWeight = FontWeight.SemiBold,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = XRatioPalette.Muted
            };
            var statusBadge = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = XRatioPalette.Surface,
                BorderBrush = XRatioPalette.Border,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = status
            };
            var title = new TextBlock
            {
                Text = L(step.Title),
                FontSize = 11.5,
                FontWeight = FontWeight.SemiBold,
                Foreground = XRatioPalette.Ink,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            var meta = new TextBlock
            {
                Text = L("To do"),
                FontSize = 9.5,
                FontWeight = FontWeight.SemiBold,
                Foreground = XRatioPalette.Subtle,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 130
            };
            var metaPill = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = meta
            };
            var chevron = new TextBlock
            {
                Text = "›",
                FontSize = 17,
                Foreground = XRatioPalette.Subtle,
                Width = 10,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var rowButton = new Button
            {
                Tag = $"OnboardingSidebarStep{index + 1}",
                MinHeight = 44,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = XRatioPalette.Surface,
                BorderBrush = XRatioPalette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(8, 4),
                Content = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                    ColumnSpacing = 4,
                    Children =
                    {
                        statusBadge,
                        Place(title, column: 1),
                        Place(metaPill, column: 2),
                        Place(chevron, column: 3)
                    }
                }
            };
            AutomationProperties.SetName(rowButton, L(step.Title));
            rowButton.Classes.Add("onboarding-capsule");
            rowButton.Styles.Add(new Style(selector =>
                selector.OfType<Button>().Class("onboarding-capsule").Class(":pointerover"))
            {
                Setters =
                {
                    new Setter(Button.BackgroundProperty, XRatioPalette.NeutralSoft),
                    new Setter(Button.BorderBrushProperty, XRatioPalette.Border),
                    new Setter(Button.BorderThicknessProperty, new Thickness(1))
                }
            });
            rowButton.Styles.Add(new Style(selector =>
                selector.OfType<Button>().Class("onboarding-capsule").Class(":pressed"))
            {
                Setters =
                {
                    new Setter(Button.BackgroundProperty, XRatioPalette.AccentSoft),
                    new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                    new Setter(Button.BorderThicknessProperty, new Thickness(1))
                }
            });
            ToolTip.SetTip(
                rowButton,
                $"{L(step.Title)}: {L(SidebarOnboardingDescription(step))}");
            rowButton.Click += async (_, _) => await OpenOnboardingSidebarStepAsync(stepIndex);
            rows.Children.Add(rowButton);
            _onboardingSidebarRows.Add(
                new OnboardingSidebarRowView(
                    stepIndex,
                    rowButton,
                    statusBadge,
                    status,
                    title,
                    meta,
                    metaPill,
                    chevron));
        }

        _onboardingSidebarPrevious.Tag = "OnboardingSidebarPrevious";
        _onboardingSidebarPrevious.Content = "←";
        StyleButton(_onboardingSidebarPrevious, ButtonTone.Quiet, 26);
        _onboardingSidebarPrevious.Width = 26;
        _onboardingSidebarPrevious.MinWidth = 26;
        _onboardingSidebarPrevious.Height = 26;
        _onboardingSidebarPrevious.MinHeight = 36;
        _onboardingSidebarPrevious.Padding = new Thickness(0);
        _onboardingSidebarPrevious.CornerRadius = new CornerRadius(13);
        _onboardingSidebarPrevious.Click += (_, _) =>
        {
            if (_onboardingStepIndex <= 0)
                return;
            _onboardingStepIndex--;
            RefreshOnboarding();
        };

        _onboardingSidebarNext.Tag = "OnboardingSidebarNext";
        _onboardingSidebarNext.Content = "→";
        StyleButton(_onboardingSidebarNext, ButtonTone.Quiet, 26);
        _onboardingSidebarNext.Width = 26;
        _onboardingSidebarNext.MinWidth = 26;
        _onboardingSidebarNext.Height = 26;
        _onboardingSidebarNext.MinHeight = 36;
        _onboardingSidebarNext.Padding = new Thickness(0);
        _onboardingSidebarNext.CornerRadius = new CornerRadius(13);
        _onboardingSidebarNext.Click += async (_, _) => await MoveToNextOnboardingStepAsync();

        // Navigation arrows belong to the focused overlay and overview card.
        // Keeping another footer in the rail made the compact Task Rows feel
        // like a second pager and pushed the last rows below Support.
        _onboardingSidebarPrevious.IsVisible = false;
        _onboardingSidebarNext.IsVisible = false;
        _onboardingSidebarDots.IsVisible = false;

        // These controls keep the existing automation/accessibility contract;
        // the capsule rows are the visible direct actions now.
        _onboardingSidebarAction.Tag = "OnboardingSidebarAction";
        _onboardingSidebarAction.Content = "Settings →";
        _onboardingSidebarAction.MinHeight = 36;
        _onboardingSidebarAction.IsVisible = false;
        _onboardingSidebarAction.Click += async (_, _) =>
            await OpenOnboardingSidebarStepAsync(_onboardingStepIndex);
        _onboardingSidebarDone.Tag = "OnboardingSidebarDone";
        _onboardingSidebarDone.Content = "✓";
        _onboardingSidebarDone.MinHeight = 36;
        _onboardingSidebarDone.IsVisible = false;
        _onboardingSidebarDone.Click += async (_, _) => await MarkCurrentOnboardingStepAsync();
        var legacyContract = new StackPanel
        {
            IsVisible = false,
            Children =
            {
                _onboardingSidebarCounter,
                _onboardingSidebarStatusIcon,
                _onboardingSidebarTitle,
                _onboardingSidebarDescription,
                _onboardingSidebarDetail,
                _onboardingSidebarAction,
                _onboardingSidebarDone,
                _onboardingSidebarPrevious,
                _onboardingSidebarDots,
                _onboardingSidebarNext
            }
        };

        return new Border
        {
            Tag = "OnboardingSidebarCard",
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            ClipToBounds = true,
            Child = new StackPanel
            {
                Spacing = 8,
                Children = { rows, legacyContract }
            }
        };
    }
}
