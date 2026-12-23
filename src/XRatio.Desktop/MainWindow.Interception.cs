using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using XRatio.Core.Announcements;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private Control BuildTorrentsTab()
    {
        var copyHash = new MenuItem { Header = "Copy Info Hash" };
        copyHash.Click += async (_, _) => await CopySelectedTorrentHashAsync();
        var resetStatistics = new MenuItem { Header = "Reset Statistics" };
        resetStatistics.Click += async (_, _) => await ResetSelectedTorrentAsync();
        ConfigureContextMenuItem(copyHash);
        ConfigureContextMenuItem(resetStatistics);
        _torrents.ContextMenu = new ContextMenu
        {
            Items = { copyHash, resetStatistics },
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4)
        };

        ConfigureList(_torrents);
        _torrentsEmptyState.IsHitTestVisible = false;
        _torrentsEmptyState.HorizontalAlignment = HorizontalAlignment.Center;
        _torrentsEmptyState.VerticalAlignment = VerticalAlignment.Center;
        _torrentsEmptyState.Spacing = 4;
        _torrentsEmptyState.Children.Add(new TextBlock
        {
            Text = "No tracked torrents yet",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = XRatioPalette.Ink,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        _torrentsEmptyState.Children.Add(new TextBlock
        {
            Text = "Tracker announcements will appear here automatically.",
            FontSize = 12,
            Foreground = XRatioPalette.Muted,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        var torrentSurface = new Border
        {
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12),
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
                RowSpacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Torrent name · tracker · peers · status · transfer counters · last announce",
                        FontSize = 12,
                        Foreground = XRatioPalette.Muted,
                        FontFeatures = XRatioPalette.TabularNumbers,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    Place(_torrents, row: 1),
                    Place(_torrentsEmptyState, row: 1)
                }
            }
        };
        return BuildTabLayout(
            "Interception",
            "Tracked sessions stay visible here as announcements arrive.",
            torrentSurface);
    }

    private void RefreshTorrents(bool rebuild = false)
    {
        RenderTorrents(rebuild);
        _ = RefreshTorrentNamesAsync();
    }

    private async Task RefreshTorrentNamesAsync()
    {
        if (_torrentNamesRefreshing)
            return;
        _torrentNamesRefreshing = true;
        try
        {
            // Large libraries hold thousands of .torrent files. Parsing them on
            // the UI thread froze the window at startup.
            if (await Task.Run(() => _torrentNames.Refresh()) && !_exiting)
                RenderTorrents();
        }
        catch (Exception exception)
        {
            Trace.TraceWarning($"Torrent names could not be refreshed: {exception.Message}");
        }
        finally
        {
            _torrentNamesRefreshing = false;
        }
    }

    /// <summary>
    /// Synchronizes the list with the tracked torrents. Unchanged rows keep
    /// their controls, so one announce does not redraw the whole library.
    /// <paramref name="rebuild"/> recreates every row after a language change.
    /// </summary>
    private void RenderTorrents(bool rebuild = false)
    {
        _torrentsRefreshPending = false;
        var selectedHash = GetSelectedTorrentRow()?.Snapshot.InfoHash;
        var existing = new Dictionary<string, ListBoxItem>(StringComparer.Ordinal);
        if (rebuild)
            _torrents.Items.Clear();
        else
            foreach (var item in _torrents.Items.OfType<ListBoxItem>())
                if (item.Tag is TorrentRow known)
                    existing[known.Snapshot.InfoHash] = item;
        var desired = new List<ListBoxItem>();
        var torrents = _transformer.GetSnapshots();
        var seedOnly = _transformer.IsSeedOnlyStandby;
        foreach (var torrent in torrents)
        {
            var name = _torrentNames.Resolve(torrent.InfoHash) ?? "Torrent";
            var row = new TorrentRow(torrent, L(GetTorrentStatus(torrent, seedOnly)), name);
            desired.Add(existing.TryGetValue(torrent.InfoHash, out var item) && Equals(item.Tag, row)
                ? item
                : BuildTorrentListItem(row));
        }
        SynchronizeItems(_torrents.Items, desired);
        if (selectedHash is not null &&
            GetSelectedTorrentRow()?.Snapshot.InfoHash != selectedHash)
            _torrents.SelectedItem = desired.FirstOrDefault(item =>
                item.Tag is TorrentRow selected && selected.Snapshot.InfoHash == selectedHash);
        _torrentsEmptyState.IsVisible = _torrents.ItemCount == 0;
        UpdateOverviewMetrics(torrents);
    }

    /// <summary>
    /// Makes <paramref name="items"/> match <paramref name="desired"/> with the
    /// fewest removals and insertions for lists ordered by recent activity.
    /// </summary>
    private static void SynchronizeItems(ItemCollection items, IReadOnlyList<ListBoxItem> desired)
    {
        var wanted = desired.ToHashSet();
        for (var index = items.Count - 1; index >= 0; index--)
            if (items[index] is not ListBoxItem item || !wanted.Contains(item))
                items.RemoveAt(index);

        for (var index = 0; index < desired.Count; index++)
        {
            if (index < items.Count && ReferenceEquals(items[index], desired[index]))
                continue;
            items.Remove(desired[index]);
            items.Insert(index, desired[index]);
        }
    }

    private string GetTorrentStatus(TorrentSnapshot torrent, bool seedOnly)
    {
        if (_paused)
            return "Paused";
        if (seedOnly)
            return "Seed-only standby";
        return torrent.IncompletePeers < _settings.MinimumPeers
            ? "Waiting for leechers"
            : "Ready";
    }

    private async Task CopySelectedTorrentHashAsync()
    {
        if (GetSelectedTorrentRow() is not { } row)
        {
            AddActivity("Select a torrent before copying its info hash.");
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            AddActivity("Clipboard is unavailable.");
            return;
        }
        await clipboard.SetTextAsync(row.Snapshot.InfoHash);
        AddActivity($"Copied info hash to clipboard: {row.Snapshot.InfoHash}");
    }

    private async Task ResetSelectedTorrentAsync()
    {
        if (GetSelectedTorrentRow() is not { } row)
        {
            AddActivity("Select a torrent before resetting its statistics.");
            return;
        }
        if (!await ConfirmResetAsync(row.Snapshot.InfoHash))
            return;

        if (_transformer.ResetTorrent(row.Snapshot.InfoHash))
        {
            RefreshTorrents(rebuild: true);
            RequestTorrentStatePersistence();
            AddActivity($"Reset stats for torrent hash: {AbbreviateHash(row.Snapshot.InfoHash)}");
        }
    }

    private TorrentRow? GetSelectedTorrentRow() => _torrents.SelectedItem switch
    {
        TorrentRow row => row,
        ListBoxItem { Tag: TorrentRow row } => row,
        _ => null
    };

    private async Task<bool> ConfirmResetAsync(string infoHash)
    {
        var confirmed = false;
        var dialog = new Window
        {
            Title = "Reset Statistics",
            Width = 480,
            Height = 210,
            CanResize = false,
            Background = XRatioPalette.Canvas,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var yes = CreateButton("Reset", ButtonTone.Primary, 90);
        var cancel = CreateButton("Cancel", ButtonTone.Secondary, 90);
        yes.Click += (_, _) =>
        {
            confirmed = true;
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();
        dialog.Content = new Border
        {
            Background = XRatioPalette.Surface,
            BorderBrush = XRatioPalette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(10),
            Padding = new Thickness(18),
            Child = new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = string.Format(
                            CultureInfo.InvariantCulture,
                            L("Reset all tracked statistics for {0}?"),
                            AbbreviateHash(infoHash)),
                        Foreground = XRatioPalette.Ink,
                        FontSize = 14,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8,
                        Children = { cancel, yes }
                    }
                }
            }
        };
        ApplyLocalization(dialog);
        await dialog.ShowDialog(this);
        return confirmed;
    }

    private ListBoxItem BuildTorrentListItem(TorrentRow row)
    {
        var snapshot = row.Snapshot;
        var lastAnnounce = snapshot.LastAnnounce?.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                           ?? "—";
        var tracker = MaskTrackerUrl(snapshot.Tracker);
        var identity = string.Format(
            CultureInfo.InvariantCulture,
            L("{0} · {1}/{2} peers · {3} · last {4}"),
            tracker,
            snapshot.CompletePeers,
            snapshot.IncompletePeers,
            row.Status,
            lastAnnounce);
        var counters = string.Format(
            CultureInfo.InvariantCulture,
            L("Actual ↓ {0} ↑ {1} left {2}   ·   Reported ↓ {3} ↑ {4} left {5}"),
            FormatBytes(snapshot.ActualDownloaded),
            FormatBytes(snapshot.ActualUploaded),
            FormatBytes(snapshot.ActualLeft),
            FormatBytes(snapshot.ReportedDownloaded),
            FormatBytes(snapshot.ReportedUploaded),
            FormatBytes(snapshot.ReportedLeft));
        var content = new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(4, 4),
            Children =
            {
                new TextBlock
                {
                    Text = row.Name,
                    Foreground = XRatioPalette.Ink,
                    FontSize = 12.5,
                    FontWeight = FontWeight.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                new TextBlock
                {
                    Text = identity,
                    Foreground = XRatioPalette.Muted,
                    FontSize = 12,
                    FontFeatures = XRatioPalette.TabularNumbers,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                BuildTransferComparison(snapshot)
            }
        };
        var surface = new Border
        {
            Padding = new Thickness(4, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = content
        };
        ToolTip.SetTip(surface, $"{row.Name}\n{identity}\n{counters}\n{L("Info hash")}: {snapshot.InfoHash}");
        return new ListBoxItem
        {
            Tag = row,
            Content = surface,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            MinHeight = 62
        };
    }
}
