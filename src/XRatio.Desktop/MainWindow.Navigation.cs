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

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildHeader()
    {
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                BuildLogo(),
                new StackPanel
                {
                    Spacing = 1,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "XRatio",
                            FontSize = 15,
                            FontWeight = FontWeight.Bold,
                            Foreground = XRatioPalette.Ink,
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = "LOCAL RATIO CONTROL",
                            FontSize = 8.5,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = XRatioPalette.Subtle,
                            LetterSpacing = 1.1
                        }
                    }
                }
            }
        };

        _statusIndicator.Width = 7;
        _statusIndicator.Height = 7;
        _statusIndicator.CornerRadius = new CornerRadius(4);
        _statusIndicator.Background = XRatioPalette.Subtle;
        _statusIndicator.VerticalAlignment = VerticalAlignment.Center;
        var statusBadge = new Border
        {
            Background = XRatioPalette.MetricSurface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { _statusIndicator, _status }
            }
        };

        var surfaceHint = new TextBlock
        {
            Text = "LOCAL / MONITORING",
            FontSize = 9,
            FontWeight = FontWeight.SemiBold,
            Foreground = XRatioPalette.Subtle,
            LetterSpacing = 1.3,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _toggle, _pause, _hide }
        };

        var header = new Border
        {
            Background = XRatioPalette.Topbar,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 10),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                ColumnSpacing = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    Place(brand),
                    Place(surfaceHint, column: 1),
                    Place(statusBadge, column: 2),
                    Place(actions, column: 3)
                }
            }
        };
        header.SizeChanged += (_, _) =>
        {
            var compact = header.Bounds.Width < 980;
            surfaceHint.IsVisible = !compact;
            _status.MaxWidth = compact ? 180 : 250;
        };
        return header;
    }

    private static Control BuildLogo()
    {
        using var iconStream = AssetLoader.Open(new Uri("avares://XRatio/Assets/XRatio-app-icon-v5.png"));
        var bitmap = new Bitmap(iconStream);
        return new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(9),
            ClipToBounds = true,
            Child = new Image
            {
                Source = bitmap,
                Stretch = Stretch.UniformToFill
            }
        };
    }

    private Button BuildBugReportNavigationButton()
    {
        _bugReportButton.Tag = "BugReportAction";
        _bugReportButton.Content = new PathIcon
        {
            Tag = "BugReportIcon",
            Data = StreamGeometry.Parse(
                // Keep the inner contour wound in the opposite direction so
                // the circle remains hollow with Avalonia's non-zero fill.
                "M11 17h2v-2h-2v2zM12 0C18.627 0 24 5.373 24 12S18.627 24 12 24 0 18.627 0 12 5.373 0 12 0zM12 2C7.029 2 2 7.029 2 12s5.029 10 10 10 10-5.029 10-10S16.971 2 12 2zM11 7h2v6h-2V7z"),
            Width = 16,
            Height = 16,
            Foreground = XRatioPalette.Muted,
            VerticalAlignment = VerticalAlignment.Center
        };
        _bugReportButton.Background = Brushes.Transparent;
        _bugReportButton.BorderBrush = Brushes.Transparent;
        _bugReportButton.BorderThickness = new Thickness(0);
        _bugReportButton.CornerRadius = new CornerRadius(18);
        _bugReportButton.Width = 36;
        _bugReportButton.MinWidth = 36;
        _bugReportButton.Height = 44;
        _bugReportButton.MinHeight = 44;
        _bugReportButton.Padding = new Thickness(0);
        _bugReportButton.Margin = new Thickness(0, 2, 0, 2);
        _bugReportButton.VerticalAlignment = VerticalAlignment.Center;
        _bugReportButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        _bugReportButton.VerticalContentAlignment = VerticalAlignment.Center;
        _bugReportButton.Foreground = XRatioPalette.Muted;
        _bugReportButton.Classes.Add("bug-report-nav-action");
        _bugReportButton.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("bug-report-nav-action").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.AccentSoft),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.Accent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
        _bugReportButton.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("bug-report-nav-action").Class(":pressed"))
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
        _bugReportButton.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("bug-report-nav-action").Class(":focus-visible"))
        {
            Setters =
            {
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
        AutomationProperties.SetName(_bugReportButton, L("Report a bug"));
        ToolTip.SetTip(_bugReportButton, L("Report a bug on GitHub"));
        _bugReportButton.Click += async (_, _) => await OpenBugReportAsync();
        return _bugReportButton;
    }

    private static Grid BuildGuideIcon() =>
        new()
        {
            Tag = "GuideIcon",
            Width = 16,
            Height = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new PathIcon
                {
                    Tag = "GuideIconRing",
                    Data = StreamGeometry.Parse(
                        // Keep the inner contour wound in the opposite direction so
                        // the circle remains hollow with Avalonia's non-zero fill.
                        "M12 0C18.627 0 24 5.373 24 12S18.627 24 12 24 0 18.627 0 12 5.373 0 12 0zM12 2C7.029 2 2 7.029 2 12s5.029 10 10 10 10-5.029 10-10S16.971 2 12 2z"),
                    Width = 16,
                    Height = 16,
                    Foreground = XRatioPalette.Muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock
                {
                    Tag = "NavIcon",
                    Text = "?",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 11,
                    FontWeight = FontWeight.SemiBold,
                    Width = 16,
                    Height = 16,
                    TextAlignment = TextAlignment.Center,
                    Foreground = XRatioPalette.Muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -1, 0, 0)
                }
            }
        };

    private Button BuildGitHubNavigationButton()
    {
        var button = new Button
        {
            Tag = "GitHubAction",
            Content = new PathIcon
            {
                Data = StreamGeometry.Parse(
                    "M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61-.546-1.387-1.333-1.757-1.333-1.757-1.089-.745.084-.729.084-.729 1.205.084 1.84 1.236 1.84 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.21 0 1.595-.015 2.875-.015 3.265 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12z"),
                Width = 16,
                Height = 16,
                Foreground = XRatioPalette.Muted
            },
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(18),
            Width = 36,
            MinWidth = 36,
            Height = 44,
            MinHeight = 44,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 2, 0, 2),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Foreground = XRatioPalette.Muted
        };
        button.Classes.Add("github-nav-action");
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("github-nav-action").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, XRatioPalette.AccentSoft),
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.ForegroundProperty, XRatioPalette.Accent),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("github-nav-action").Class(":pressed"))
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
            selector.OfType<Button>().Class("github-nav-action").Class(":focus-visible"))
        {
            Setters =
            {
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1)),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(18))
            }
        });
        AutomationProperties.SetName(button, L("Open XRatio on GitHub"));
        if (button.Content is PathIcon githubIcon)
        {
            githubIcon.Foreground = button.Foreground;
            button.PropertyChanged += (_, e) =>
            {
                if (e.Property == ForegroundProperty) githubIcon.Foreground = button.Foreground;
            };
        }
        ToolTip.SetTip(button, L("Open XRatio on GitHub"));
        button.Click += async (_, _) => await OpenRepositoryAsync();
        return button;
    }

    private async Task OpenRepositoryAsync()
    {
        if (!await ConfirmDangerousActionAsync(
                "Open GitHub in browser",
                "This will open the XRatio GitHub page in your default browser.",
                "Open browser",
                browserAction: true))
            return;

        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is null || !await launcher.LaunchUriAsync(new Uri(RepositoryUrl)))
                _updateStatus.Text = L("Could not open GitHub repository");
        }
        catch (Exception) when (!_exiting)
        {
            _updateStatus.Text = L("Could not open GitHub repository");
        }
    }

    private async Task OpenBugReportAsync()
    {
        if (!await ConfirmDangerousActionAsync(
                "Open bug report in browser",
                "This will open the GitHub issue form in your default browser.",
                "Open browser",
                browserAction: true))
            return;

        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is null || !await launcher.LaunchUriAsync(new Uri(BugReportUrl)))
                _updateStatus.Text = L("Could not open bug report");
        }
        catch (Exception) when (!_exiting)
        {
            _updateStatus.Text = L("Could not open bug report");
        }
    }

    private Control BuildNavigation()
    {
        var panel = BuildNavigationPanel(
            BuildNavigationGroup(
                "Monitoring",
                divider: false,
                (0, "\uE80F", "Overview"),
                (1, "\uE895", "Interception")),
            BuildNavigationGroup(
                "Control",
                divider: true,
                (2, "\uE768", "Simulation"),
                (3, "\uE81C", "Activity")),
            BuildNavigationGroup(
                "System",
                divider: true,
                (4, "\uE713", "Settings"),
                (5, "\uE83D", "Platform")),
            BuildOnboardingNavigationGroup(),
            BuildSupportNavigationGroup());

        return new Border
        {
            Width = 250,
            Background = XRatioPalette.NavCanvas,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 8, 14, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = panel
        };
    }

    private Border BuildNavigationPanel(params Control[] groups)
    {
        var upperGroups = new StackPanel { Spacing = 0 };
        // Keep the tour in its own rail row. If it lives in the same scroll
        // surface as the six regular destinations, only the first two task
        // capsules remain visible above the fixed Support footer.
        var hasFixedOnboarding = groups.Length >= 2;
        var regularGroupCount = hasFixedOnboarding
            ? Math.Max(0, groups.Length - 2)
            : Math.Max(0, groups.Length - 1);
        foreach (var group in groups.Take(regularGroupCount))
            upperGroups.Children.Add(group);

        var upperScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = upperGroups,
            ClipToBounds = true,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var content = new Grid
        {
            RowDefinitions = hasFixedOnboarding
                ? new RowDefinitions("*,Auto,Auto")
                : new RowDefinitions("*,Auto"),
            ClipToBounds = true
        };
        content.Children.Add(upperScroll);
        if (hasFixedOnboarding)
        {
            var onboardingScroll = new ScrollViewer
            {
                Tag = "OnboardingRailScroll",
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = groups[^2],
                ClipToBounds = true,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                MaxHeight = 280
            };
            content.Children.Add(Place(onboardingScroll, row: 1));
            content.Children.Add(Place(groups[^1], row: 2));
        }
        else
        {
            content.Children.Add(Place(groups[^1], row: 1));
        }

        return new Border
        {
            Background = XRatioPalette.NavPanel,
            BorderBrush = XRatioPalette.NavBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(8, 10, 8, 12),
            MinHeight = 390,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = content
        };
    }

    private StackPanel BuildNavigationGroup(
        string section,
        bool divider,
        params (int? Index, string Glyph, string Label)[] items)
    {
        var group = new StackPanel { Spacing = 0 };
        group.Children.Add(BuildNavigationSection(section, divider));
        foreach (var (index, glyph, label) in items)
            group.Children.Add(BuildNavigationButton(index, glyph, label));
        return group;
    }

    private StackPanel BuildSupportNavigationGroup()
    {
        var group = new StackPanel { Spacing = 0 };
        // Keep the Support heading on the same content rail as every other
        // navigation section; the action row can still use the full width.
        group.Children.Add(BuildNavigationSection("Support", divider: true, horizontalMargin: 4));

        var guide = BuildNavigationButton(
            null,
            string.Empty,
            "Guide",
            icon: BuildGuideIcon());
        guide.Height = 44;
        guide.VerticalAlignment = VerticalAlignment.Center;
        guide.VerticalContentAlignment = VerticalAlignment.Center;
        var bugReport = BuildBugReportNavigationButton();
        var github = BuildGitHubNavigationButton();
        group.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"),
            RowDefinitions = new RowDefinitions("48"),
            ColumnSpacing = 4,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Place(guide),
                Place(bugReport, column: 1),
                Place(github, column: 2),
                Place(_updateIndicator, column: 3)
            }
        });
        return group;
    }

    private StackPanel BuildOnboardingNavigationGroup()
    {
        var group = _onboardingNavigationGroup;
        group.Spacing = 0;
        group.Children.Clear();
        group.Children.Add(BuildNavigationSection("Get started", divider: true));

        var onboarding = BuildNavigationButton(
            null,
            "\uE768",
            "Onboarding",
            OpenOnboardingFromNavigationAsync);
        onboarding.Tag = "OnboardingNavAction";

        if (onboarding.Content is Border headerRow)
        {
            headerRow.Padding = new Thickness(12, 6, 8, 6);
            headerRow.Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Tag = "NavIcon",
                        Text = "\uE768",
                        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                        FontSize = 14,
                        Width = 16,
                        TextAlignment = TextAlignment.Center,
                        Foreground = XRatioPalette.Muted,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    Place(
                        new TextBlock
                        {
                            Tag = "OnboardingSidebarLabel",
                            Text = "Onboarding",
                            FontSize = 12.5,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = XRatioPalette.Ink,
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        column: 1),
                    Place(
                        _onboardingChecklistProgress,
                        column: 2)
                }
            };
        }

        _onboardingChecklistProgress.Tag = "OnboardingChecklistProgress";
        _onboardingChecklistProgress.Text = $"0/{OnboardingSteps.Count}";
        _onboardingChecklistProgress.FontSize = 10;
        _onboardingChecklistProgress.FontWeight = FontWeight.SemiBold;
        _onboardingChecklistProgress.Foreground = XRatioPalette.Accent;
        _onboardingChecklistProgress.VerticalAlignment = VerticalAlignment.Center;

        var dismiss = _onboardingSidebarClose;
        dismiss.Tag = "OnboardingSidebarClose";
        dismiss.Content = BuildCloseGlyph(CloseGlyphSize);
        // Keep the close affordance quiet at rest and give it a compact,
        // centered hover target. The custom template forwards the Button
        // brushes so the bubble is rendered consistently by every theme.
        dismiss.Template = new FuncControlTemplate<Button>((button, _) => new Border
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
        dismiss.Classes.Add("onboarding-sidebar-close");
        dismiss.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("onboarding-sidebar-close").Class(":pointerover"))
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
        dismiss.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("onboarding-sidebar-close").Class(":pressed"))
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
        dismiss.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("onboarding-sidebar-close").Class(":focus-visible"))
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
        dismiss.Width = CloseButtonSize;
        dismiss.MinWidth = CloseButtonSize;
        dismiss.Height = CloseButtonSize;
        dismiss.MinHeight = CloseButtonSize;
        dismiss.Padding = new Thickness(0);
        dismiss.Margin = new Thickness(0);
        dismiss.Background = Brushes.Transparent;
        dismiss.BorderBrush = Brushes.Transparent;
        dismiss.BorderThickness = new Thickness(0);
        dismiss.CornerRadius = new CornerRadius(CloseButtonSize / 2);
        dismiss.Foreground = XRatioPalette.Subtle;
        dismiss.Opacity = 0.78;
        dismiss.HorizontalContentAlignment = HorizontalAlignment.Center;
        dismiss.VerticalContentAlignment = VerticalAlignment.Center;
        dismiss.HorizontalAlignment = HorizontalAlignment.Center;
        dismiss.VerticalAlignment = VerticalAlignment.Center;
        dismiss.PointerEntered += (_, _) => SetCloseButtonHoverState(dismiss, hovered: true);
        dismiss.PointerExited += (_, _) => SetCloseButtonHoverState(dismiss, hovered: false);
        dismiss.GotFocus += (_, _) => SetCloseButtonHoverState(dismiss, hovered: true);
        dismiss.LostFocus += (_, _) => SetCloseButtonHoverState(dismiss, hovered: false);
        AutomationProperties.SetName(dismiss, L("Close onboarding"));
        ToolTip.SetTip(dismiss, L("Close onboarding"));
        dismiss.Click += async (_, eventArgs) =>
        {
            eventArgs.Handled = true;
            await DismissOnboardingAsync();
        };

        group.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 4,
            Children =
            {
                onboarding,
                Place(dismiss, column: 1)
            }
        });

        _onboardingChecklistContainer.Tag = "OnboardingChecklist";
        _onboardingChecklistContainer.Spacing = 0;
        _onboardingChecklistContainer.Margin = new Thickness(4, 0, 4, 2);
        _onboardingChecklistContainer.MinHeight = 0;
        _onboardingChecklistContainer.ClipToBounds = true;
        _onboardingChecklistContainer.IsVisible = false;
        group.Children.Add(_onboardingChecklistContainer);

        return group;
    }

    private static StackPanel BuildNavigationSection(
        string section,
        bool divider,
        double horizontalMargin = 4)
    {
        var header = new StackPanel
        {
            Spacing = 5,
            Margin = new Thickness(horizontalMargin, divider ? 16 : 5, horizontalMargin, 4)
        };
        if (divider)
        {
            header.Children.Add(new Border
            {
                Tag = "NavDivider",
                Height = 1,
                Background = XRatioPalette.NavBorder,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 3)
            });
        }

        header.Children.Add(new TextBlock
        {
            Tag = "NavSection",
            Text = section,
            // Keep group labels grounded in the familiar desktop UI face.
            // A slightly larger medium cut reads like a native section heading,
            // rather than a tiny over-designed metadata label.
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            FontWeight = FontWeight.Medium,
            Foreground = XRatioPalette.Muted,
            LetterSpacing = 0,
            VerticalAlignment = VerticalAlignment.Center
        });
        return header;
    }

    private Button BuildNavigationButton(
        int? index,
        string glyph,
        string label,
        Func<Task>? action = null,
        Control? icon = null)
    {
        var row = BuildNavRow(glyph, label, icon);
        var button = new Button
        {
            Tag = index is int tabIndex
                ? tabIndex
                : action is null ? "GuideAction" : "OnboardingAction",
            Content = row,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(0),
            Margin = new Thickness(0, 2),
            MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(button, L(label));
        button.Classes.Add("nav-button");
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("nav-button").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(Button.BackgroundProperty, Brushes.Transparent),
                new Setter(Button.BorderBrushProperty, XRatioPalette.NavBorder)
            }
        });
        button.Styles.Add(new Style(selector =>
            selector.OfType<Button>().Class("nav-button").Class(":focus-visible"))
        {
            Setters =
            {
                new Setter(Button.BorderBrushProperty, XRatioPalette.Accent),
                new Setter(Button.BorderThicknessProperty, new Thickness(1))
            }
        });
        button.Click += async (_, _) =>
        {
            if (index is int tabIndex)
                _tabs.SelectedIndex = tabIndex;
            else if (action is not null)
                await action();
            else
                await ShowGuideAsync(_tabs);
        };
        _navigationItems.Add((button, row));
        return button;
    }

    private static Border BuildNavRow(string glyph, string label, Control? icon = null) =>
        new()
        {
            Tag = "NavRow",
            Padding = new Thickness(12, 8, 12, 8),
            MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(10),
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children =
                {
                    icon ?? new TextBlock
                    {
                        Tag = "NavIcon",
                        Text = glyph,
                        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                        FontSize = 14,
                        Width = 16,
                        ClipToBounds = true,
                        TextAlignment = TextAlignment.Center,
                        Foreground = XRatioPalette.Muted,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    new TextBlock
                    {
                        Tag = "NavLabel",
                        Text = label,
                        FontSize = 12.5,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = XRatioPalette.Ink,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };

    private static Control BuildNavHeader(
        string glyph,
        string label,
        string? section = null,
        bool divider = false)
    {
        var row = BuildNavRow(glyph, label);

        if (string.IsNullOrWhiteSpace(section))
            return row;

        var sectionHeader = new StackPanel
        {
            Spacing = 5,
            Margin = new Thickness(4, divider ? 12 : 5, 4, 4)
        };
        if (divider)
        {
            sectionHeader.Children.Add(new Border
            {
                Tag = "NavDivider",
                Height = 1,
                Background = XRatioPalette.Border,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 3)
            });
        }

        sectionHeader.Children.Add(new TextBlock
        {
            Tag = "NavSection",
            Text = section,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            FontWeight = FontWeight.Medium,
            Foreground = XRatioPalette.Muted,
            LetterSpacing = 0,
            VerticalAlignment = VerticalAlignment.Center
        });

        return new StackPanel
        {
            Spacing = 0,
            Children = { sectionHeader, row }
        };
    }

    private static TabItem CreateTabItem(
        string glyph,
        string header,
        Control content,
        string? section = null,
        bool divider = false) =>
        new()
        {
            Header = BuildNavHeader(glyph, header, section, divider),
            Tag = header,
            Content = content,
            Template = new FuncControlTemplate<TabItem>((tab, _) => new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Child = new ContentPresenter
                {
                    Name = "PART_HeaderPresenter",
                    Content = tab.Header,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch
                }
            }),
            MinWidth = 184,
            MinHeight = 44,
            Margin = new Thickness(8, 1, 8, 1),
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
}
