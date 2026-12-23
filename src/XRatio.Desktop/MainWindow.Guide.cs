using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using XRatio.Core.Configuration;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private async Task ShowGuideAsync(TabControl tabs)
    {
        var tabName = tabs.SelectedItem is TabItem { Tag: string tag }
            ? tag
            : "Overview";
        var dialog = new Window
        {
            Title = $"XRatio Guide · {tabName}",
            Width = 720,
            Height = 620,
            MinWidth = 540,
            MinHeight = 420,
            CanResize = true,
            Background = XRatioPalette.Canvas,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var close = CreateButton("Close", ButtonTone.Secondary, 88);
        close.Click += (_, _) => dialog.Close();
        dialog.Content = BuildGuideDialog(tabName, close);
        ApplyLocalization(dialog);
        ApplyGuidePort(dialog, _settings.ListenPort);
        await dialog.ShowDialog(this);
    }

    /// <summary>
    /// The translated guide names the default port. Show the configured one so
    /// the instructions match the running proxy.
    /// </summary>
    internal static void ApplyGuidePort(Control guide, int port)
    {
        var defaultPort = new XRatioSettings().ListenPort.ToString(CultureInfo.InvariantCulture);
        var currentPort = port.ToString(CultureInfo.InvariantCulture);
        if (currentPort == defaultPort)
            return;
        foreach (var text in Descendants(guide).OfType<TextBlock>())
            text.Text = text.Text?.Replace(defaultPort, currentPort, StringComparison.Ordinal);
    }

    private static Control BuildGuideDialog(string tabName, Button close)
    {
        var page = ResolveGuidePage(tabName);
        var sections = new StackPanel
        {
            Spacing = 12,
            MaxWidth = 680,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        foreach (var section in page.Sections)
            sections.Children.Add(BuildGuideSection(section));

        var footer = new Border
        {
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 14, 0, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Children = { close }
            }
        };

        return new Border
        {
            Padding = new Thickness(24),
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*,Auto"),
                RowSpacing = 18,
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 5,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = page.Title,
                                FontSize = 24,
                                FontWeight = FontWeight.SemiBold,
                                Foreground = XRatioPalette.Ink,
                                TextWrapping = Avalonia.Media.TextWrapping.Wrap
                            },
                            new TextBlock
                            {
                                Text = page.Intro,
                                FontSize = 12.5,
                                Foreground = XRatioPalette.Muted,
                                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                                MaxWidth = 680
                            }
                        }
                    },
                    Place(
                        new ScrollViewer
                        {
                            Content = sections,
                            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                        },
                        row: 1),
                    Place(footer, row: 2)
                }
            }
        };
    }

    private static Border BuildGuideSection(GuideSection section)
    {
        var content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = section.Title,
                    FontSize = 14,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = XRatioPalette.Ink
                },
                new TextBlock
                {
                    Text = section.Description,
                    FontSize = 12,
                    Foreground = XRatioPalette.Muted,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            }
        };
        foreach (var step in section.Steps)
        {
            // A horizontal StackPanel measures text with infinite width, which
            // cuts long steps instead of wrapping them.
            content.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 8,
                Children =
                {
                    new Border
                    {
                        Width = 5,
                        Height = 5,
                        CornerRadius = new CornerRadius(3),
                        Background = XRatioPalette.Accent,
                        Margin = new Thickness(2, 7, 0, 0),
                        VerticalAlignment = VerticalAlignment.Top
                    },
                    Place(new TextBlock
                    {
                        Text = step,
                        FontSize = 12,
                        Foreground = XRatioPalette.Ink,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    }, column: 1)
                }
            });
        }

        if (!string.IsNullOrWhiteSpace(section.ImageAsset))
        {
            using var imageStream = AssetLoader.Open(new Uri(section.ImageAsset));
            var screenshot = new Bitmap(imageStream);
            content.Children.Add(new Border
            {
                Background = XRatioPalette.SurfaceRaised,
                BorderBrush = XRatioPalette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = new Image
                {
                    Source = screenshot,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    MaxWidth = 640
                }
            });
        }

        return new Border
        {
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Child = content
        };
    }

    private static GuidePage ResolveGuidePage(string tabName) => tabName switch
    {
        "Simulation" => new(
            "Simulation guide",
            "Build a session in a few steps, then control it from the session list.",
            [
                new GuideSection(
                    "1. Import a torrent",
                    "The torrent file provides the metadata and the tracker list used by the session.",
                    [
                        "In Torrent file, click Browse… and select one .torrent file.",
                        "Check the selected tracker, info hash and size in Torrent info."
                    ]),
                new GuideSection(
                    "2. Set the announce profile",
                    "The main form contains the values that will be announced to the selected tracker.",
                    [
                        "Set upload and download speeds, or keep + Random values enabled to vary them between the configured limits.",
                        "Choose the client profile and the finished percentage in Options.",
                        "Use the Stop controls only when the session should end automatically."
                    ]),
                new GuideSection(
                    "3. Review Advanced",
                    "Advanced contains the tracker identity and optional outbound proxy settings.",
                    [
                        "Listening port and Peers requested control the identity sent by the session.",
                        "Proxy address is optional; enter an absolute address when the tracker connection must go through a proxy."
                    ]),
                new GuideSection(
                    "4. Add, then start",
                    "Adding saves the configuration. Starting is the explicit action that begins tracker communication.",
                    [
                        "Click Add session to create the session in the list.",
                        "Select the new session, then click ▶  Start. The action changes to ■  Stop while it is running."
                    ]),
                new GuideSection(
                    "5. Monitor the session",
                    "The session row shows state, ratio, transfer counters, peers and the next announce time.",
                    [
                        "Use Manual update for an immediate update while the session is running.",
                        "Select a stopped session and click Remove when it is no longer needed."
                    ]),
                new GuideSection(
                    "Safety note",
                    "Tracker rules still apply to every session.",
                    [
                        "Use simulation only with torrents and trackers for which you are authorized."
                    ])
            ]),
        "Interception" => new(
            "Interception guide",
            "Follow tracker activity observed through the local proxy.",
            [
                new GuideSection(
                    "Start the proxy",
                    "Use Start in the top bar after checking the proxy settings.",
                    ["The status indicator in the header shows whether the proxy is active or paused."]),
                new GuideSection(
                    "Read tracked sessions",
                    "Each row contains the torrent hash, tracker, peers, status, counters and the last announce time.",
                    ["Select a row to access its available actions, including copying the info hash or resetting statistics."])
            ]),
        "Activity" => new(
            "Activity guide",
            "Use the event stream to understand what the proxy and simulations are doing.",
            [
                new GuideSection(
                    "Read the latest events",
                    "New entries are added as proxy decisions, imports and simulation actions happen.",
                    ["Scroll to review recent events; the list keeps the latest 500 entries."])
            ]),
        "Settings" => new(
            "Settings guide",
            "Adjust the local proxy behavior and save the changes from this tab.",
            [
                new GuideSection(
                    "Change a value",
                    "Connection, ratio shaping and reporting options are grouped by purpose.",
                    ["Edit the fields, review the toggles, then click Save changes in the Settings tab."]),
                BuildQbittorrentGuideSection(),
                new GuideSection(
                    "Keep the scope clear",
                    "XRatio listens locally and does not handle payload or peer traffic.",
                    [
                        "Keep Listen on localhost only enabled unless you have a specific, authorized reason to change the deployment boundary.",
                        "Use only torrents and trackers for which you are authorized, and follow the tracker rules."
                    ])
            ]),
        "Platform" => new(
            "Platform guide",
            "Manage system integration and HTTPS trust for the current machine.",
            [
                new GuideSection(
                    "HTTPS interception",
                    "The installation CA is used only to inspect HTTPS tracker traffic through the local proxy.",
                    [ForPlatform(
                    "Enable HTTPS interception when needed, and remove CA trust when XRatio should no longer be trusted by the current Windows user.",
                    "Enable HTTPS interception when needed, and remove CA trust when XRatio should no longer be trusted by this computer.")]),
                new GuideSection(
                    "Startup behavior",
                    "Configure whether XRatio starts with the user session and whether it opens minimized to the tray.",
                    ["Review the platform capability text before enabling an integration."])
            ]),
        "Overview" => new(
            "Overview guide",
            "Use this tab to check the current runtime at a glance.",
            [
                new GuideSection(
                    "Read the status",
                    "The summary shows proxy state, tracked torrents, active versus configured simulations and reported upload.",
                    ["Start or pause the proxy from the top bar; the overview updates as activity changes."]),
                BuildQbittorrentGuideSection()
            ]),
        _ => new(
            $"{tabName} guide",
            "This guide follows the active XRatio tab.",
            [
                new GuideSection(
                    "Get started",
                    "Use the visible controls from top to bottom, then check the activity and status feedback.",
                    ["If an action is unavailable, select the relevant row or complete the required fields first."])
            ])
    };

    private static GuideSection BuildQbittorrentGuideSection() => new(
        "Configure qBittorrent or another torrent client",
        "Route tracker announces through the local XRatio HTTP proxy before checking the ratio.",
        [
            "Start XRatio and verify that the header shows HTTP/HTTPS active on 127.0.0.1:3773.",
            "In qBittorrent, open Tools > Options > Connection.",
            "Under Proxy Server, choose HTTP, set Host to 127.0.0.1 and Port to 3773.",
            "Enable Perform hostname lookup via proxy and Use proxy for BitTorrent purposes. Leave Use proxy for peer connections disabled because XRatio handles tracker announces only.",
            "For Deluge, Transmission, Tixati, BiglyBT, Vuze or another client, open Settings/Preferences and find Connection, Network or Proxy. Use HTTP, server 127.0.0.1 and port 3773. Enable tracker/BitTorrent proxying and leave peer connections disabled when that option is separate.",
            "In XRatio Settings > Announce behavior, download reporting is kept at zero. Use Pause or Stop when you need to suspend announce rewriting; Pretend to seed remains optional.",
            "Click Apply, then OK. Check the Interception tab in XRatio for the next tracker announce.",
            "If the ratio still changes, check the port, proxy type and tracker policy. A proxy cannot force a tracker to accept or freeze a ratio."
        ],
        "avares://XRatio/Assets/qbittorrent-proxy-settings.png");
}
