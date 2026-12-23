using XRatio.Core.Announcements;

namespace XRatio.Core.Configuration;

public static class SessionStatistics
{
    public static XRatioSettings StartSession(XRatioSettings settings) =>
        settings with { Sessions = settings.Sessions == int.MaxValue ? int.MaxValue : settings.Sessions + 1 };

    public static XRatioSettings AddSessionTotals(
        XRatioSettings settings,
        IReadOnlyCollection<TorrentSnapshot> snapshots,
        TimeSpan elapsed)
    {
        return settings with
        {
            LifetimeRuntimeSeconds = AddNonNegative(
                settings.LifetimeRuntimeSeconds,
                Math.Max(0, (long)elapsed.TotalSeconds)),
            LifetimeActualDownloaded = AddNonNegative(
                settings.LifetimeActualDownloaded,
                Total(snapshots, item => item.ActualDownloadedTotal)),
            LifetimeActualUploaded = AddNonNegative(
                settings.LifetimeActualUploaded,
                Total(snapshots, item => item.ActualUploadedTotal)),
            LifetimeReportedDownloaded = AddNonNegative(
                settings.LifetimeReportedDownloaded,
                Total(snapshots, item => item.ReportedDownloadedTotal)),
            LifetimeReportedUploaded = AddNonNegative(
                settings.LifetimeReportedUploaded,
                Total(snapshots, item => item.ReportedUploadedTotal))
        };
    }

    private static long Total(
        IReadOnlyCollection<TorrentSnapshot> snapshots,
        Func<TorrentSnapshot, long> selector) =>
        snapshots.Aggregate(0L, (total, item) => AddNonNegative(total, selector(item)));

    // Counters come from the torrent client and saturate at long.MaxValue. An
    // overflow here would abort the final save when the application exits.
    private static long AddNonNegative(long baseline, long delta)
    {
        baseline = Math.Max(0, baseline);
        delta = Math.Max(0, delta);
        return delta > long.MaxValue - baseline ? long.MaxValue : baseline + delta;
    }
}

