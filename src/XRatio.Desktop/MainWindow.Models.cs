using System.Globalization;
using XRatio.Core.Announcements;
using XRatio.Core.Simulation;

namespace XRatio.Desktop;

public sealed partial class MainWindow
{
    private sealed record TorrentRow(TorrentSnapshot Snapshot, string Status, string Name)
    {
        public override string ToString()
        {
            var lastAnnounce = Snapshot.LastAnnounce?.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                               ?? "—";
            return $"{Name} | {MaskTrackerUrl(Snapshot.Tracker)} | " +
                   $"{Snapshot.CompletePeers}/{Snapshot.IncompletePeers} | {Status} | " +
                   $"{FormatBytes(Snapshot.ActualDownloaded)}/{FormatBytes(Snapshot.ActualUploaded)}/{FormatBytes(Snapshot.ActualLeft)} | " +
                   $"{FormatBytes(Snapshot.ReportedDownloaded)}/{FormatBytes(Snapshot.ReportedUploaded)}/{FormatBytes(Snapshot.ReportedLeft)} | " +
                   lastAnnounce;
        }
    }

    private sealed record SimulationEntry(SimulationSession Session, SimulationOptions Options);

    internal enum ActivityLevel
    {
        Info,
        Success,
        Warning,
        Error
    }

    private sealed record ActivityEntry(
        DateTimeOffset Timestamp,
        ActivityLevel Level,
        string Source,
        string Summary,
        string Detail,
        string CanonicalMessage)
    {
        public static ActivityEntry Create(
            string message,
            ActivityLevel level,
            string source,
            DateTimeOffset timestamp)
        {
            var canonicalMessage = message.Trim();
            var separator = canonicalMessage.IndexOf(':');
            return separator is > 0 and < 48
                ? new ActivityEntry(
                    timestamp,
                    level,
                    source,
                    canonicalMessage[..separator].Trim(),
                    canonicalMessage[(separator + 1)..].Trim(),
                    canonicalMessage)
                : new ActivityEntry(timestamp, level, source, canonicalMessage, string.Empty, canonicalMessage);
        }
    }

    private sealed record GuidePage(
        string Title,
        string Intro,
        IReadOnlyList<GuideSection> Sections);

    private sealed record GuideSection(
        string Title,
        string Description,
        IReadOnlyList<string> Steps,
        string? ImageAsset = null);

    private sealed record SimulationRow(SimulationSnapshot Snapshot)
    {
        public Guid Id => Snapshot.Id;

        public override string ToString()
        {
            var ratio = double.IsPositiveInfinity(Snapshot.Ratio)
                ? "∞"
                : Snapshot.Ratio.ToString("0.000", CultureInfo.InvariantCulture);
            var next = Snapshot.NextAnnounce?.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";
            return $"{Snapshot.State}: {Snapshot.Name}. Ratio {ratio}. " +
                   $"Uploaded {FormatBytes(Snapshot.Uploaded)} at {FormatBytes(Snapshot.UploadRate)}/s. " +
                   $"Downloaded {FormatBytes(Snapshot.Downloaded)} at {FormatBytes(Snapshot.DownloadRate)}/s. " +
                   $"Peers: {Snapshot.Seeders} seeders, {Snapshot.Leechers} leechers. Next announce: {next}.";
        }
    }
}
