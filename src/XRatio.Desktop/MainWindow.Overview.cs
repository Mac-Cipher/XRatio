using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using XRatio.Core.Announcements;
using XRatio.Core.Simulation;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildOverviewTab()
    {
        _startupFailureTitle.Text = "Interception could not start";
        _startupFailureTitle.FontSize = 14;
        _startupFailureTitle.FontWeight = FontWeight.SemiBold;
        _startupFailureTitle.Foreground = XRatioPalette.Danger;
        _startupFailureDetail.FontSize = 12;
        _startupFailureDetail.Foreground = XRatioPalette.Ink;
        _startupFailureDetail.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _overviewReportedKpi.FontSize = 14;
        _overviewReportedKpi.FontWeight = FontWeight.Bold;
        _overviewReportedKpi.Foreground = XRatioPalette.Ink;
        _overviewReportedKpi.FontFeatures = XRatioPalette.TabularNumbers;
        var resolveStartup = CreateButton("Open Settings", ButtonTone.Secondary, 116);
        resolveStartup.Click += (_, _) =>
        {
            _tabs.SelectedIndex = 4;
            _port.Focus();
        };
        _startupFailureBanner.Background = XRatioPalette.DangerSoft;
        _startupFailureBanner.BorderBrush = XRatioPalette.DangerBorder;
        _startupFailureBanner.BorderThickness = new Thickness(1);
        _startupFailureBanner.CornerRadius = new CornerRadius(7);
        _startupFailureBanner.Padding = new Thickness(14, 12);
        _startupFailureBanner.IsVisible = false;
        _startupFailureBanner.Child = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 16,
            Children =
            {
                new StackPanel
                {
                    Spacing = 3,
                    Children = { _startupFailureTitle, _startupFailureDetail }
                },
                Place(resolveStartup, column: 1)
            }
        };

        var runtime = new Border
        {
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            // Clip nested surfaces to the card radius so the upper corners
            // keep the same restrained geometry as the outer border.
            ClipToBounds = true,
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
                Children =
                {
                    BuildRuntimeHero(),
                    Place(
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,*"),
                            Children =
                            {
                                BuildRuntimeRow("Tracked torrents", "Announcements observed", _overviewTorrentKpi, true),
                                Place(BuildRuntimeRow("Simulations", "Active / configured", _overviewSimulationKpi, false), column: 1)
                            }
                        },
                        row: 1),
                    Place(
                        new Border
                        {
                            BorderBrush = XRatioPalette.Border,
                            BorderThickness = new Thickness(0, 1, 0, 0),
                            Padding = new Thickness(16, 12),
                            Child = new Grid
                            {
                                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                                Children =
                                {
                                    new StackPanel
                                    {
                                        Spacing = 2,
                                        Children =
                                        {
                                            new TextBlock
                                            {
                                                Text = "Reported upload",
                                                FontSize = 11,
                                                FontWeight = FontWeight.SemiBold,
                                                Foreground = XRatioPalette.Muted
                                            },
                                            new TextBlock
                                            {
                                                Text = "Current session",
                                                FontSize = 10.5,
                                                Foreground = XRatioPalette.Subtle
                                            }
                                        }
                                    },
                                    Place(_overviewReportedKpi, column: 1)
                                }
                            }
                        },
                        row: 2)
                }
            }
        };

        var modes = new Border
        {
            Background = XRatioPalette.SurfaceRaised,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = new StackPanel
            {
                Children =
                {
                    new Border
                    {
                        Padding = new Thickness(18, 16, 18, 12),
                        Child = new StackPanel
                        {
                            Spacing = 3,
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = "OPERATING MODES",
                                    FontSize = 9,
                                    FontWeight = FontWeight.Bold,
                                    Foreground = XRatioPalette.Accent,
                                    LetterSpacing = 1.25
                                },
                                new TextBlock
                                {
                                    Text = "Intercept a client or run an independent simulation.",
                                    FontSize = 14,
                                    FontWeight = FontWeight.Bold,
                                    Foreground = XRatioPalette.Ink,
                                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                                }
                            }
                        }
                    },
                    BuildModeRow(
                        "Interception",
                        "Rewrite tracker announces from a real client through the local proxy.",
                        "LOCAL",
                        XRatioPalette.Accent,
                        divider: true),
                    BuildModeRow(
                        "Simulation",
                        "Run independent .torrent sessions with controlled counters and rates.",
                        "CONTROLLED",
                        XRatioPalette.Positive,
                        divider: false)
                }
            }
        };
        var trust = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 8,
            Margin = new Thickness(2, 2, 0, 0),
            Children =
            {
                new Border
                {
                    Width = 6,
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = XRatioPalette.Positive,
                    VerticalAlignment = VerticalAlignment.Center
                },
                Place(new TextBlock
                {
                    Text = "Tracker announces only — payloads and peer traffic remain untouched.",
                    FontSize = 12,
                    Foreground = XRatioPalette.Muted,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }, column: 1)
            }
        };
        var alerts = new StackPanel
        {
            Spacing = 10,
            Children = { _startupFailureBanner, BuildHttpsBlockedBanner() }
        };
        var onboarding = BuildOverviewOnboardingCard();
        var content = new Grid
        {
            MaxWidth = 980,
            // Keep the overlay scrollbar outside the cards and their actions.
            Margin = new Thickness(0, 0, 16, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
            ColumnDefinitions = new ColumnDefinitions("1.45*,1*"),
            ColumnSpacing = 16,
            RowSpacing = 14,
            Children =
            {
                Place(alerts, column: 0),
                Place(runtime, row: 1, column: 0),
                Place(modes, row: 1, column: 1),
                Place(trust, row: 2, column: 0),
                Place(onboarding, row: 3, column: 0)
            }
        };
        Grid.SetColumnSpan(alerts, 2);
        Grid.SetColumnSpan(trust, 2);
        Grid.SetColumnSpan(onboarding, 2);
        UpdateOverviewMetrics();
        _overviewScroller.Tag = "OverviewScroll";
        MakeAdaptivePair(content, runtime, modes, 860, 1, 1.45, 1);
        _overviewScroller.Content = content;
        _overviewScroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _overviewScroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        return BuildTabLayout("Overview", "Current runtime status.", _overviewScroller);
    }

    private Border BuildHttpsBlockedBanner()
    {
        _httpsBlockedTitle.Text = "HTTPS trackers are blocked";
        _httpsBlockedTitle.FontSize = 14;
        _httpsBlockedTitle.FontWeight = FontWeight.SemiBold;
        _httpsBlockedTitle.Foreground = XRatioPalette.Warning;
        _httpsBlockedDetail.FontSize = 12;
        _httpsBlockedDetail.Foreground = XRatioPalette.Ink;
        _httpsBlockedDetail.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        var openPlatform = CreateButton("Open Platform", ButtonTone.Primary, 128);
        openPlatform.VerticalAlignment = VerticalAlignment.Center;
        openPlatform.Click += (_, _) => SelectTabAndReveal(5, _certificateStatus);
        _httpsBlockedBanner.Tag = "HttpsBlockedBanner";
        _httpsBlockedBanner.Background = XRatioPalette.SurfaceRaised;
        _httpsBlockedBanner.BorderBrush = XRatioPalette.Warning;
        _httpsBlockedBanner.BorderThickness = new Thickness(1);
        _httpsBlockedBanner.CornerRadius = new CornerRadius(7);
        _httpsBlockedBanner.Padding = new Thickness(14, 12);
        _httpsBlockedBanner.IsVisible = false;
        _httpsBlockedBanner.Child = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 16,
            Children =
            {
                new StackPanel
                {
                    Spacing = 3,
                    Children = { _httpsBlockedTitle, _httpsBlockedDetail }
                },
                Place(openPlatform, column: 1)
            }
        };
        return _httpsBlockedBanner;
    }

    /// <summary>
    /// Explains why HTTPS trackers fail. The client only shows a connection
    /// error, so without this the cause stays invisible to the user.
    /// </summary>
    private void ShowHttpsBlocked(string? host)
    {
        if (!string.IsNullOrWhiteSpace(host))
            _blockedHttpsHost = host;
        RefreshHttpsBlockedBanner();
    }

    private void RefreshHttpsBlockedBanner()
    {
        _httpsBlockedBanner.IsVisible = _blockedHttpsHost is not null && !_certificateTrusted;
        if (_blockedHttpsHost is not null)
            _httpsBlockedDetail.Text = string.Format(
                CultureInfo.InvariantCulture,
                L("{0} uses HTTPS. Approve the local certificate to intercept it. Until then its announces are blocked, so your real statistics are never sent."),
                _blockedHttpsHost);
    }

    private Control BuildOverviewOnboardingCard()
    {
        _overviewOnboardingCounter.FontSize = 10.5;
        _overviewOnboardingCounter.FontWeight = FontWeight.SemiBold;
        _overviewOnboardingCounter.Foreground = XRatioPalette.Subtle;
        // Keep the step counter and completion check on the same visual
        // baseline instead of letting the larger check glyph float upward.
        _overviewOnboardingCounter.VerticalAlignment = VerticalAlignment.Bottom;
        _overviewOnboardingProgress.FontSize = 10.5;
        _overviewOnboardingProgress.FontWeight = FontWeight.SemiBold;
        _overviewOnboardingProgress.Foreground = XRatioPalette.Accent;
        _overviewOnboardingProgress.VerticalAlignment = VerticalAlignment.Center;

        _overviewOnboardingStatusIcon.FontSize = 14;
        _overviewOnboardingStatusIcon.FontWeight = FontWeight.Bold;
        _overviewOnboardingStatusIcon.VerticalAlignment = VerticalAlignment.Bottom;

        _overviewOnboardingTitle.FontSize = 18;
        _overviewOnboardingTitle.FontWeight = FontWeight.SemiBold;
        _overviewOnboardingTitle.Foreground = XRatioPalette.Ink;
        _overviewOnboardingTitle.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _overviewOnboardingDescription.FontSize = 13.5;
        _overviewOnboardingDescription.LineHeight = 20;
        _overviewOnboardingDescription.Foreground = XRatioPalette.Muted;
        _overviewOnboardingDescription.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _overviewOnboardingDetail.FontSize = 13;
        _overviewOnboardingDetail.FontWeight = FontWeight.SemiBold;
        _overviewOnboardingDetail.Foreground = XRatioPalette.Ink;
        _overviewOnboardingDetail.TextWrapping = Avalonia.Media.TextWrapping.Wrap;

        _overviewOnboardingDots.Orientation = Orientation.Horizontal;
        _overviewOnboardingDots.Spacing = 5;
        _overviewOnboardingDots.HorizontalAlignment = HorizontalAlignment.Center;
        _overviewOnboardingDots.VerticalAlignment = VerticalAlignment.Center;
        _overviewOnboardingDots.IsVisible = false;
        for (var index = 0; index < OnboardingSteps.Count; index++)
        {
            _overviewOnboardingDots.Children.Add(new Border
            {
                Tag = index,
                Width = 5,
                Height = 5,
                CornerRadius = new CornerRadius(3),
                Background = XRatioPalette.Border,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        _overviewOnboardingAction.Tag = "OverviewOnboardingAction";
        StyleButton(_overviewOnboardingAction, ButtonTone.Primary, 0);
        _overviewOnboardingAction.MinHeight = 36;
        _overviewOnboardingAction.HorizontalAlignment = HorizontalAlignment.Right;
        _overviewOnboardingAction.HorizontalContentAlignment = HorizontalAlignment.Center;
        _overviewOnboardingAction.Padding = new Thickness(14, 4);
        _overviewOnboardingAction.CornerRadius = new CornerRadius(18);
        _overviewOnboardingAction.IsVisible = false;
        _overviewOnboardingAction.Click += async (_, _) => await RunOnboardingActionAsync();

        _overviewOnboardingDone.Tag = "OverviewOnboardingDone";
        _overviewOnboardingDone.Content = "Mark as configured";
        // This is the primary acknowledgement in the qBittorrent step. Keep
        // it visually distinct from the quiet pager controls so it is obvious
        // what the user should press after applying the proxy settings.
        StyleButton(_overviewOnboardingDone, ButtonTone.Primary, 164);
        _overviewOnboardingDone.MinWidth = 164;
        _overviewOnboardingDone.MinHeight = 40;
        _overviewOnboardingDone.Padding = new Thickness(16, 8);
        _overviewOnboardingDone.CornerRadius = new CornerRadius(9);
        _overviewOnboardingDone.Click += async (_, _) => await MarkCurrentOnboardingStepAsync();

        _overviewOnboardingPrevious.Tag = "OverviewOnboardingPrevious";
        _overviewOnboardingPrevious.Content = "←";
        StyleButton(_overviewOnboardingPrevious, ButtonTone.Quiet, 30);
        _overviewOnboardingPrevious.Width = 30;
        _overviewOnboardingPrevious.MinWidth = 30;
        _overviewOnboardingPrevious.Height = 36;
        _overviewOnboardingPrevious.MinHeight = 36;
        _overviewOnboardingPrevious.Padding = new Thickness(0);
        _overviewOnboardingPrevious.CornerRadius = new CornerRadius(18);
        _overviewOnboardingPrevious.Click += (_, _) =>
        {
            if (_onboardingStepIndex <= 0)
                return;
            _onboardingStepIndex--;
            RefreshOnboarding();
        };

        _overviewOnboardingNext.Tag = "OverviewOnboardingNext";
        _overviewOnboardingNext.Content = "→";
        StyleButton(_overviewOnboardingNext, ButtonTone.Quiet, 30);
        _overviewOnboardingNext.Width = 30;
        _overviewOnboardingNext.MinWidth = 30;
        _overviewOnboardingNext.Height = 36;
        _overviewOnboardingNext.MinHeight = 36;
        _overviewOnboardingNext.Padding = new Thickness(0);
        _overviewOnboardingNext.CornerRadius = new CornerRadius(18);
        _overviewOnboardingNext.Click += async (_, _) => await MoveToNextOnboardingStepAsync();

        _overviewOnboardingClose.Tag = "OverviewOnboardingClose";
        _overviewOnboardingClose.Content = BuildCloseGlyph(CloseGlyphSize);
        StyleButton(_overviewOnboardingClose, ButtonTone.Quiet, 24);
        // Keep a full 36px target so the close action is easy to hit without
        // changing the title/progress alignment around it.
        _overviewOnboardingClose.Width = CloseButtonSize;
        _overviewOnboardingClose.MinWidth = CloseButtonSize;
        _overviewOnboardingClose.Height = CloseButtonSize;
        _overviewOnboardingClose.MinHeight = CloseButtonSize;
        _overviewOnboardingClose.Padding = new Thickness(0);
        _overviewOnboardingClose.FontSize = 15;
        _overviewOnboardingClose.FontWeight = FontWeight.Normal;
        _overviewOnboardingClose.CornerRadius = new CornerRadius(CloseButtonSize / 2);
        _overviewOnboardingClose.Background = Brushes.Transparent;
        _overviewOnboardingClose.BorderBrush = Brushes.Transparent;
        _overviewOnboardingClose.BorderThickness = new Thickness(0);
        _overviewOnboardingClose.Foreground = XRatioPalette.Subtle;
        _overviewOnboardingClose.Opacity = 0.78;
        _overviewOnboardingClose.HorizontalContentAlignment = HorizontalAlignment.Center;
        _overviewOnboardingClose.VerticalContentAlignment = VerticalAlignment.Center;
        _overviewOnboardingClose.HorizontalAlignment = HorizontalAlignment.Center;
        _overviewOnboardingClose.VerticalAlignment = VerticalAlignment.Center;
        _overviewOnboardingClose.PointerEntered += (_, _) =>
            SetCloseButtonHoverState(_overviewOnboardingClose, hovered: true);
        _overviewOnboardingClose.PointerExited += (_, _) =>
            SetCloseButtonHoverState(_overviewOnboardingClose, hovered: false);
        _overviewOnboardingClose.GotFocus += (_, _) =>
            SetCloseButtonHoverState(_overviewOnboardingClose, hovered: true);
        _overviewOnboardingClose.LostFocus += (_, _) =>
            SetCloseButtonHoverState(_overviewOnboardingClose, hovered: false);
        _overviewOnboardingClose.Template = new FuncControlTemplate<Button>((button, _) => new Border
        {
            [!Border.BackgroundProperty] = button[!Button.BackgroundProperty],
            [!Border.BorderBrushProperty] = button[!Button.BorderBrushProperty],
            [!Border.BorderThicknessProperty] = button[!Button.BorderThicknessProperty],
            [!Border.CornerRadiusProperty] = button[!Button.CornerRadiusProperty],
            Child = new ContentPresenter
            {
                [!ContentPresenter.ContentProperty] = button[!Button.ContentProperty],
                [!ContentPresenter.HorizontalContentAlignmentProperty] =
                    button[!Button.HorizontalContentAlignmentProperty],
                [!ContentPresenter.VerticalContentAlignmentProperty] =
                    button[!Button.VerticalContentAlignmentProperty]
            }
        });
        _overviewOnboardingClose.Classes.Add("onboarding-overview-close");
        _overviewOnboardingClose.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("onboarding-overview-close").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.NeutralSoft),
                new Setter(Button.BorderBrushProperty, XRatioPalette.NavBorder),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.Ink),
                new Setter(Button.OpacityProperty, 1d),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(12))
            }
        });
        _overviewOnboardingClose.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("onboarding-overview-close").Class(":pressed"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.NeutralSoft),
                new Setter(Button.BorderBrushProperty, XRatioPalette.NavBorder),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.Ink),
                new Setter(Button.OpacityProperty, 1d),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(12))
            }
        });
        _overviewOnboardingClose.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("onboarding-overview-close").Class(":focus-visible"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.NeutralSoft),
                new Setter(Button.BorderBrushProperty, XRatioPalette.NavBorder),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.Ink),
                new Setter(Button.OpacityProperty, 1d),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(12))
            }
        });
        AutomationProperties.SetName(_overviewOnboardingClose, L("Close onboarding"));
        ToolTip.SetTip(_overviewOnboardingClose, L("Close onboarding"));
        _overviewOnboardingClose.Click += async (_, _) => await DismissOnboardingAsync();

        var detail = new Border
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(0),
            Margin = new Thickness(0, 2, 0, 4),
            Child = _overviewOnboardingDetail
        };

        using (var imageStream = AssetLoader.Open(
                   new Uri("avares://XRatio/Assets/qbittorrent-proxy-settings.png")))
        {
            var screenshot = new Bitmap(imageStream);
            _overviewTorrentClientScreenshot.Tag = "OnboardingQbittorrentScreenshot";
            _overviewTorrentClientScreenshot.Background = XRatioPalette.MetricSurface;
            _overviewTorrentClientScreenshot.BorderBrush = XRatioPalette.Border;
            _overviewTorrentClientScreenshot.BorderThickness = new Thickness(1);
            _overviewTorrentClientScreenshot.CornerRadius = new CornerRadius(10);
            _overviewTorrentClientScreenshot.Padding = new Thickness(10);
            _overviewTorrentClientScreenshot.ClipToBounds = true;
            _overviewTorrentClientScreenshot.HorizontalAlignment = HorizontalAlignment.Center;
            _overviewTorrentClientScreenshot.MaxWidth = 560;
            _overviewTorrentClientScreenshot.Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    _overviewTorrentClientScreenshotTitle,
                    CreateScreenshotExpandButton(),
                    new Image
                    {
                        // Keep the complete Proxy Server group in frame. The
                        // previous 600px crop stopped before its right edge,
                        // which made the port row look truncated in the guide.
                        Source = new CroppedBitmap(screenshot, new PixelRect(176, 328, 809, 319)),
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        MaxWidth = 540,
                        MaxHeight = 230
                    }
                }
            };
        }

        _overviewTorrentClientScreenshotTitle.FontSize = 9.5;
        _overviewTorrentClientScreenshotTitle.FontWeight = FontWeight.Bold;
        _overviewTorrentClientScreenshotTitle.Foreground = XRatioPalette.Accent;
        _overviewTorrentClientScreenshotTitle.LetterSpacing = 0.8;

        _overviewOtherTorrentClientsDescription.FontSize = 12.5;
        _overviewOtherTorrentClientsDescription.LineHeight = 18;
        _overviewOtherTorrentClientsDescription.Foreground = XRatioPalette.Muted;
        _overviewOtherTorrentClientsDescription.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _overviewOtherTorrentClientsHint.Tag = "OnboardingOtherTorrentClients";
        _overviewOtherTorrentClientsHint.Background = Brushes.Transparent;
        _overviewOtherTorrentClientsHint.BorderBrush = XRatioPalette.Border;
        _overviewOtherTorrentClientsHint.BorderThickness = new Thickness(0, 1, 0, 0);
        _overviewOtherTorrentClientsHint.Padding = new Thickness(0, 9, 0, 0);
        _overviewOtherTorrentClientsHint.Child = new StackPanel
        {
            Spacing = 3,
            Children =
                {
                _overviewOtherTorrentClientsTitle,
                _overviewOtherTorrentClientsDescription
            }
        };
        _overviewOtherTorrentClientsTitle.FontSize = 9.5;
        _overviewOtherTorrentClientsTitle.FontWeight = FontWeight.Bold;
        _overviewOtherTorrentClientsTitle.Foreground = XRatioPalette.Subtle;
        _overviewOtherTorrentClientsTitle.LetterSpacing = 0.8;

        var actions = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
            ColumnSpacing = 8,
            Children =
            {
                _overviewOnboardingDots,
                Place(_overviewOnboardingDone, column: 2),
                Place(_overviewOnboardingAction, column: 3)
            }
        };

        var footer = new Grid
        {
            IsVisible = false,
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 6,
            Children =
            {
                _overviewOnboardingPrevious,
                Place(_overviewOnboardingNext, column: 2)
            }
        };

        var stepCard = new Border
        {
            Tag = "OverviewOnboardingStepPanel",
            MaxWidth = 600,
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18),
            Margin = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                        ColumnSpacing = 8,
                        Children =
                        {
                            _overviewOnboardingCounter,
                            Place(_overviewOnboardingStatusIcon, column: 2)
                        }
                    },
                    new StackPanel
                    {
                        Spacing = 4,
                        Children = { _overviewOnboardingTitle, _overviewOnboardingDescription }
                    },
                    detail,
                    _overviewTorrentClientScreenshot,
                    _overviewOtherTorrentClientsHint,
                    actions,
                    footer
                }
            }
        };

        var taskRows = BuildOnboardingSidebarCapsules();
        var stepLayout = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("0.72*,1.28*"),
            ColumnSpacing = 14,
            RowSpacing = 12,
            Children = { taskRows, Place(stepCard, column: 1) }
        };
        MakeAdaptivePair(stepLayout, taskRows, stepCard, 800, 0, 0.72, 1.28);
        _overviewOnboardingCard.Tag = "OverviewOnboardingCard";
        _overviewOnboardingCard.Background = Brushes.Transparent;
        _overviewOnboardingCard.BorderBrush = XRatioPalette.Border;
        _overviewOnboardingCard.BorderThickness = new Thickness(0, 1, 0, 1);
        _overviewOnboardingCard.CornerRadius = new CornerRadius(0);
        _overviewOnboardingCard.Padding = new Thickness(0, 12, 0, 14);
        _overviewOnboardingCard.HorizontalAlignment = HorizontalAlignment.Stretch;
        _overviewOnboardingCard.Child = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            RowSpacing = 10,
            Children =
            {
                new Grid
                {
                    // Keep the fixed close column the same width as the
                    // resting button so the X stays aligned with the
                    // header's right edge before and during hover.
                    ColumnDefinitions = new ColumnDefinitions($"*,Auto,{CloseButtonSize}"),
                    ColumnSpacing = 6,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "GET STARTED",
                            FontSize = 9,
                            FontWeight = FontWeight.Bold,
                            Foreground = XRatioPalette.Accent,
                            LetterSpacing = 1.15,
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        Place(_overviewOnboardingProgress, column: 1),
                        Place(_overviewOnboardingClose, column: 2)
                    }
                },
                Place(
                    stepLayout,
                    row: 1)
            }
        };
        return _overviewOnboardingCard;
    }

    private Border BuildRuntimeHero()
    {
        _overviewProxyKpi.FontSize = 29;
        _overviewProxyKpi.FontWeight = FontWeight.Bold;
        _overviewProxyKpi.Foreground = XRatioPalette.Ink;
        _overviewProxyKpi.FontFeatures = XRatioPalette.TabularNumbers;
        _overviewProxyIndicator.Width = 10;
        _overviewProxyIndicator.Height = 10;
        _overviewProxyIndicator.CornerRadius = new CornerRadius(5);
        _overviewProxyIndicator.Background = XRatioPalette.Subtle;
        _overviewProxyIndicator.VerticalAlignment = VerticalAlignment.Top;
        _overviewProxyIndicator.Margin = new Thickness(0, 5, 0, 0);
        return new Border
        {
            Background = XRatioPalette.MetricSurface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            // The hero owns the card's first background layer. Round its top
            // corners too so that layer cannot square off the outer border.
            CornerRadius = new CornerRadius(5, 5, 0, 0),
            Padding = new Thickness(18, 17, 18, 16),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = "PROXY CHANNEL",
                                FontSize = 9,
                                FontWeight = FontWeight.Bold,
                                Foreground = XRatioPalette.Accent,
                                LetterSpacing = 1.25
                            },
                            _overviewProxyKpi,
                            new TextBlock
                            {
                                Text = "Local tracker interception · HTTP / HTTPS",
                                FontSize = 11,
                                Foreground = XRatioPalette.Muted
                            }
                        }
                    },
                    Place(_overviewProxyIndicator, column: 1)
                }
            }
        };
    }

    private static Border BuildModeRow(
        string title,
        string description,
        string state,
        SolidColorBrush stateBrush,
        bool divider)
    {
        return new Border
        {
            BorderBrush = XRatioPalette.Border,
            BorderThickness = divider ? new Thickness(0, 1, 0, 0) : new Thickness(0),
            Padding = new Thickness(18, 15),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 14,
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = title,
                                FontSize = 12.5,
                                FontWeight = FontWeight.Bold,
                                Foreground = XRatioPalette.Ink
                            },
                            new TextBlock
                            {
                                Text = description,
                                FontSize = 11,
                                Foreground = XRatioPalette.Muted,
                                TextWrapping = Avalonia.Media.TextWrapping.Wrap
                            }
                        }
                    },
                    Place(
                        new TextBlock
                        {
                            Text = state,
                            FontSize = 9,
                            FontWeight = FontWeight.Bold,
                            Foreground = stateBrush,
                            LetterSpacing = 1,
                            VerticalAlignment = VerticalAlignment.Top
                        },
                        column: 1)
                }
            }
        };
    }

    private static Border BuildRuntimeRow(
        string label,
        string caption,
        TextBlock value,
        bool divider)
    {
        value.Text = "—";
        value.FontSize = 19;
        value.FontWeight = FontWeight.Bold;
        value.Foreground = XRatioPalette.Ink;
        value.FontFeatures = XRatioPalette.TabularNumbers;
        value.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            BorderBrush = XRatioPalette.Border,
            BorderThickness = divider ? new Thickness(0, 0, 0, 1) : new Thickness(0),
            Padding = new Thickness(18, 15),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 24,
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 3,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = label,
                                Foreground = XRatioPalette.Ink,
                                FontSize = 11,
                                FontWeight = FontWeight.SemiBold
                            },
                            new TextBlock
                            {
                                Text = caption,
                                Foreground = XRatioPalette.Subtle,
                                FontSize = 10.5
                            }
                        }
                    },
                    Place(value, column: 1)
                }
            }
        };
    }

    private void UpdateOverviewMetrics(IReadOnlyList<TorrentSnapshot>? torrents = null)
    {
        _overviewProxyKpi.Text = L(_proxy?.IsRunning == true ? _paused ? "Paused" : "Active" : "Stopped");
        _pause.IsEnabled = _proxy?.IsRunning == true;
        _statusIndicator.Background = _startupFailureBanner.IsVisible
            ? XRatioPalette.Danger
            : _proxy?.IsRunning == true
                ? _paused ? XRatioPalette.Warning : XRatioPalette.Positive
                : XRatioPalette.Subtle;
        _overviewProxyIndicator.Background = _statusIndicator.Background;
        var snapshots = torrents ?? _transformer.GetSnapshots();
        _overviewTorrentKpi.Text = snapshots.Count.ToString(CultureInfo.InvariantCulture);
        UpdateSimulationKpi();
        _overviewReportedKpi.Text = FormatBytes(snapshots.Sum(torrent => torrent.ReportedUploadedTotal));
        RefreshOnboarding();
    }

    private void UpdateSimulationKpi()
    {
        var active = _simulationEntries.Values.Count(entry => entry.Session.State == SimulationState.Running);
        _overviewSimulationKpi.Text = $"{active} / {_simulationEntries.Count}";
    }
}
