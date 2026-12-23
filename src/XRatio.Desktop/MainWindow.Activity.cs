using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildActivityTab()
    {
        ConfigureList(_activity);
        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("72,86,*"),
            ColumnSpacing = 10,
            Margin = new Thickness(10, 0, 10, 6),
            Children =
            {
                BuildActivityHeader("Time"),
                Place(BuildActivityHeader("Level · source"), column: 1),
                Place(BuildActivityHeader("Event details"), column: 2)
            }
        };
        var content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children = { header, Place(BuildListSurface(_activity), row: 1) }
        };
        return BuildTabLayout(
            "Activity",
            "A timestamped view of proxy, simulation and configuration events.",
            content);
    }

    private static TextBlock BuildActivityHeader(string text) => new()
    {
        Text = text,
        FontSize = 10.5,
        FontWeight = FontWeight.SemiBold,
        Foreground = XRatioPalette.Muted
    };

    private void AddActivity(
        string message,
        ActivityLevel? level = null,
        string? source = null,
        DateTimeOffset? timestamp = null,
        bool scrollIntoView = true)
    {
        var entry = ActivityEntry.Create(
            message,
            level ?? InferActivityLevel(message),
            source ?? InferActivitySource(message),
            timestamp ?? DateTimeOffset.Now);
        _activity.Items.Add(BuildActivityItem(entry));
        if (_activity.ItemCount > 500)
            _activity.Items.RemoveAt(0);
        if (scrollIntoView)
            _activity.ScrollIntoView(_activity.ItemCount - 1);
    }

    private void RefreshActivityLocalization()
    {
        var entries = _activity.Items
            .OfType<ListBoxItem>()
            .Select(item => item.Tag)
            .OfType<ActivityEntry>()
            .ToArray();
        if (entries.Length == 0)
            return;

        _activity.Items.Clear();
        foreach (var entry in entries)
            _activity.Items.Add(BuildActivityItem(entry));
        _activity.ScrollIntoView(_activity.ItemCount - 1);
    }

    private ListBoxItem BuildActivityItem(ActivityEntry entry)
    {
        var localizedEntry = ActivityEntry.Create(
            UiText.TranslateMessage(entry.CanonicalMessage, _language),
            entry.Level,
            entry.Source,
            entry.Timestamp);
        var color = entry.Level switch
        {
            ActivityLevel.Error => XRatioPalette.Danger,
            ActivityLevel.Warning => XRatioPalette.Warning,
            ActivityLevel.Success => XRatioPalette.Positive,
            _ => XRatioPalette.Muted
        };
        var needsSettings = entry.Level == ActivityLevel.Error &&
                            (entry.Detail.Contains("port", StringComparison.OrdinalIgnoreCase) ||
                             entry.Detail.Contains("socket", StringComparison.OrdinalIgnoreCase));
        Button? openSettings = null;
        if (needsSettings)
        {
            openSettings = CreateButton(L("Open Settings"), ButtonTone.Quiet, 112);
            openSettings.Click += (_, _) =>
            {
                _tabs.SelectedIndex = 4;
                _port.Focus();
            };
        }
        var details = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock
                {
                    Text = localizedEntry.Summary,
                    FontSize = 12.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = XRatioPalette.Ink,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new TextBlock
                {
                    Text = localizedEntry.Detail,
                    IsVisible = !string.IsNullOrWhiteSpace(localizedEntry.Detail),
                    FontSize = 11.5,
                    Foreground = XRatioPalette.Muted,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            }
        };
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(needsSettings ? "72,86,*,Auto" : "72,86,*"),
            ColumnSpacing = 10,
            Children =
            {
                new TextBlock
                {
                    Text = entry.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                    FontSize = 11.5,
                    Foreground = XRatioPalette.Muted,
                    FontFeatures = XRatioPalette.TabularNumbers,
                    VerticalAlignment = VerticalAlignment.Top
                },
                Place(new TextBlock
                {
                    Text = $"{L(entry.Level.ToString()).ToUpperInvariant()} · {L(entry.Source)}",
                    FontSize = 10.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = color,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Top
                }, column: 1),
                Place(details, column: 2)
            }
        };
        if (openSettings is not null)
            grid.Children.Add(Place(openSettings, column: 3));

        return new ListBoxItem
        {
            Tag = entry,
            Padding = new Thickness(10, 8),
            Content = grid
        };
    }

    internal static ActivityLevel InferActivityLevel(string message) =>
        message.Contains("error", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("could not", StringComparison.OrdinalIgnoreCase)
            ? ActivityLevel.Error
            : message.Contains("skipped", StringComparison.OrdinalIgnoreCase) ||
              message.Contains("required", StringComparison.OrdinalIgnoreCase)
                ? ActivityLevel.Warning
                : message.Contains("saved", StringComparison.OrdinalIgnoreCase) ||
                  message.Contains("enabled", StringComparison.OrdinalIgnoreCase)
                    ? ActivityLevel.Success
                    : ActivityLevel.Info;

    internal static string InferActivitySource(string message) =>
        message.Contains("simulation", StringComparison.OrdinalIgnoreCase) ? "Simulation" :
        message.StartsWith("Torrent", StringComparison.OrdinalIgnoreCase) ||
        message.StartsWith("Loaded torrent", StringComparison.OrdinalIgnoreCase) ? "Torrent" :
        message.StartsWith("HTTPS", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("CA trust", StringComparison.OrdinalIgnoreCase) ? "HTTPS" :
        message.StartsWith("Configuration", StringComparison.OrdinalIgnoreCase) ? "Settings" :
        message.StartsWith("Startup", StringComparison.OrdinalIgnoreCase) ? "Startup" : "System";
}
