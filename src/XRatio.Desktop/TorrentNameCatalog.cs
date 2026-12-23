using System.Security;
using XRatio.Core.Torrents;

namespace XRatio.Desktop;

/// <summary>
/// Resolves the human-facing name for intercepted announces from the local
/// torrent metadata retained by qBittorrent. Tracker announces carry only the
/// binary info-hash, so the client metadata is the reliable source of names.
/// </summary>
internal sealed class TorrentNameCatalog
{
    private const int MaximumTorrentFiles = 4096;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);
    private readonly object _gate = new();
    private readonly object _refreshGate = new();
    private readonly IReadOnlyList<string> _directories;
    private readonly IReadOnlyList<QbittorrentDatabase> _databases;
    private readonly Dictionary<string, CachedIdentity> _files = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _lastRefresh = DateTimeOffset.MinValue;

    public TorrentNameCatalog(
        IEnumerable<string>? directories = null,
        IEnumerable<string>? databases = null)
    {
        // qBittorrent keeps torrents.db beside its BT_backup folder.
        databases ??= directories is null
            ? GetDefaultDirectories().Select(path =>
                Path.Combine(Path.GetDirectoryName(path)!, QbittorrentDatabase.FileName))
            : [];
        _databases = databases.Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => new QbittorrentDatabase(path))
            .ToArray();
        _directories = (directories ?? GetDefaultDirectories())
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string? Resolve(string infoHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(infoHash);
        lock (_gate)
            return _names.TryGetValue(infoHash, out var name) ? name : null;
    }

    /// <summary>
    /// Rescans the client metadata and returns whether any name changed. This
    /// reads and parses files, so callers must run it away from the UI thread;
    /// <see cref="Resolve"/> never waits for the scan.
    /// </summary>
    public bool Refresh(bool force = false)
    {
        lock (_refreshGate)
        {
            var now = DateTimeOffset.UtcNow;
            if (!force && now - _lastRefresh < RefreshInterval)
                return false;
            _lastRefresh = now;
            return Scan();
        }
    }

    private bool Scan()
    {
        var currentFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var nextNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in EnumerateTorrentFiles())
        {
            currentFiles.Add(path);
            var stamp = ReadStamp(path);
            if (!_files.TryGetValue(path, out var identity) || !identity.Matches(stamp))
            {
                identity = LoadIdentity(path, stamp);
                _files[path] = identity;
            }

            if (identity.Name is not null && identity.InfoHashHex is not null)
            {
                nextNames[identity.InfoHashHex] = identity.Name;
                // Files are named after the torrent id, which is the hash
                // announced for BitTorrent v2 torrents.
                var id = Path.GetFileNameWithoutExtension(path);
                if (id.Length == 40 && id.All(char.IsAsciiHexDigit))
                    nextNames.TryAdd(id, identity.Name);
            }
        }
        foreach (var database in _databases)
            foreach (var (hash, name) in database.ReadNames())
                nextNames.TryAdd(hash, name);

        foreach (var stale in _files.Keys.Where(path => !currentFiles.Contains(path)).ToArray())
            _files.Remove(stale);

        lock (_gate)
        {
            var changed = _names.Count != nextNames.Count || nextNames.Any(item =>
                !_names.TryGetValue(item.Key, out var name) ||
                !string.Equals(name, item.Value, StringComparison.Ordinal));
            _names = nextNames;
            return changed;
        }
    }

    private IEnumerable<string> EnumerateTorrentFiles()
    {
        var count = 0;
        foreach (var directory in _directories)
        {
            string[] files;
            try
            {
                files = Directory.EnumerateFiles(directory, "*.torrent", SearchOption.TopDirectoryOnly)
                    .Take(MaximumTorrentFiles - count)
                    .ToArray();
            }
            catch (Exception exception) when (IsFilesystemEnumerationFailure(exception))
            {
                continue;
            }

            foreach (var path in files)
            {
                if (++count > MaximumTorrentFiles)
                    yield break;
                yield return path;
            }
        }
    }

    private static CachedIdentity LoadIdentity(string path, FileStamp stamp)
    {
        try
        {
            return TorrentMetadata.TryLoadIdentity(path, out var identity) && identity is not null
                ? new CachedIdentity(stamp, identity.Name.Trim(), identity.InfoHashHex)
                : new CachedIdentity(stamp, null, null);
        }
        catch (Exception exception) when (IsFilesystemEnumerationFailure(exception) ||
                                          exception is InvalidDataException)
        {
            return new CachedIdentity(stamp, null, null);
        }
    }

    private static FileStamp ReadStamp(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return new FileStamp(file.Exists, file.Length, file.LastWriteTimeUtc);
        }
        catch (Exception exception) when (IsFilesystemEnumerationFailure(exception))
        {
            return new FileStamp(false, 0, DateTime.MinValue);
        }
    }

    private static bool IsFilesystemEnumerationFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException or
        ArgumentException or NotSupportedException;

    private static IEnumerable<string> GetDefaultDirectories()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(local))
            yield return Path.Combine(local, "qBittorrent", "BT_backup");

        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrWhiteSpace(roaming))
            yield return Path.Combine(roaming, "qBittorrent", "BT_backup");

        // Linux: the standard profile, then the one of the Flatpak package.
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(userProfile))
            yield break;
        yield return Path.Combine(userProfile, ".local", "share", "qBittorrent", "BT_backup");
        yield return Path.Combine(
            userProfile, ".var", "app", "org.qbittorrent.qBittorrent", "data", "qBittorrent", "BT_backup");
    }

    private sealed record CachedIdentity(FileStamp Stamp, string? Name, string? InfoHashHex)
    {
        public bool Matches(FileStamp stamp) => Stamp == stamp;
    }

    private readonly record struct FileStamp(bool Exists, long Length, DateTime LastWriteTimeUtc);
}
