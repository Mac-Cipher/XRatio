using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using XRatio.Core.Torrents;

namespace XRatio.Desktop;

/// <summary>
/// Reads torrent names from qBittorrent's optional SQLite storage
/// (torrents.db). The database belongs to another application, so it is only
/// ever opened read-only, through the SQLite library of the system.
/// </summary>
internal sealed class QbittorrentDatabase(string path)
{
    internal const string FileName = "torrents.db";
    private const int MaximumTorrents = 4096;
    private const int BusyTimeoutMilliseconds = 500;
    private const int ResultOk = 0;
    private const int ResultRow = 100;
    private const int ResultDone = 101;
    private const int OpenReadOnly = 0x1;
    private const int OpenUri = 0x40;
    private static readonly IntPtr Transient = new(-1);

    static QbittorrentDatabase() => UseSystemSqlite(typeof(QbittorrentDatabase).Assembly);

    /// <summary>
    /// The imports name the library that ships with Windows. Other systems
    /// provide the same functions under another name.
    /// </summary>
    internal static void UseSystemSqlite(Assembly assembly)
    {
        if (!OperatingSystem.IsWindows())
            NativeLibrary.SetDllImportResolver(
                assembly,
                static (name, _, _) =>
                    name == "winsqlite3" &&
                    NativeLibrary.TryLoad(
                        OperatingSystem.IsMacOS() ? "libsqlite3.dylib" : "libsqlite3.so.0",
                        out var library)
                        ? library
                        : IntPtr.Zero);
    }

    private readonly Dictionary<string, TorrentIdentity?> _metadata = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, string> _names = new Dictionary<string, string>();
    private (FileStamp Database, FileStamp Log)? _stamp;

    /// <summary>
    /// Returns names by info hash. The database is read again only after it
    /// changed; the last good result is kept when it is briefly unavailable.
    /// </summary>
    public IReadOnlyDictionary<string, string> ReadNames()
    {
        var stamp = (FileStamp.Read(path), FileStamp.Read(path + "-wal"));
        if (!stamp.Item1.Exists)
        {
            _stamp = null;
            _metadata.Clear();
            return _names = new Dictionary<string, string>();
        }
        if (_stamp == stamp)
            return _names;

        try
        {
            _names = Query(isInUse: stamp.Item2.Exists);
            _stamp = stamp;
        }
        catch (Exception exception) when (exception is InvalidOperationException or DllNotFoundException or
                                          EntryPointNotFoundException)
        {
            // Busy, unknown schema or no system SQLite: names are optional.
        }
        return _names;
    }

    private Dictionary<string, string> Query(bool isInUse)
    {
        // Without a write-ahead log nobody has the file open. "immutable" then
        // avoids creating side files next to another application's database.
        var uri = new Uri(path).AbsoluteUri + (isInUse ? "?mode=ro" : "?immutable=1");
        var opened = sqlite3_open_v2(Utf8(uri), out var database, OpenReadOnly | OpenUri, IntPtr.Zero);
        try
        {
            if (opened != ResultOk)
                throw new InvalidOperationException($"SQLite open failed with code {opened}.");
            _ = sqlite3_busy_timeout(database, BusyTimeoutMilliseconds);

            var rows = new List<(string Id, string? CustomName)>();
            Execute(
                database,
                $"SELECT torrent_id, name FROM torrents LIMIT {MaximumTorrents}",
                parameter: null,
                statement => rows.Add((ReadText(statement, 0) ?? string.Empty, ReadText(statement, 1))));

            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, customName) in rows)
            {
                if (id.Length == 0)
                    continue;
                // Metadata never changes for a given torrent, so large blobs are
                // read once. A magnet without metadata is retried later.
                if (!_metadata.TryGetValue(id, out var identity) || identity is null)
                    _metadata[id] = identity = ReadIdentity(database, id);

                var name = string.IsNullOrWhiteSpace(customName) ? identity?.Name : customName;
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                names[id] = name.Trim();
                if (identity is not null)
                    names[identity.InfoHashHex] = name.Trim();
            }

            var known = rows.Select(row => row.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var removed in _metadata.Keys.Where(id => !known.Contains(id)).ToArray())
                _metadata.Remove(removed);
            return names;
        }
        finally
        {
            _ = sqlite3_close_v2(database);
        }
    }

    private TorrentIdentity? ReadIdentity(IntPtr database, string id)
    {
        TorrentIdentity? identity = null;
        Execute(
            database,
            "SELECT metadata FROM torrents WHERE torrent_id = ?1",
            id,
            statement =>
            {
                var length = sqlite3_column_bytes(statement, 0);
                var blob = sqlite3_column_blob(statement, 0);
                if (blob == IntPtr.Zero || length is <= 0 or > TorrentMetadata.MaxTorrentFileBytes)
                    return;
                var bytes = new byte[length];
                Marshal.Copy(blob, bytes, 0, length);
                _ = TorrentMetadata.TryReadIdentity(path, bytes, out identity);
            });
        return identity;
    }

    private static void Execute(IntPtr database, string sql, string? parameter, Action<IntPtr> readRow)
    {
        var prepared = sqlite3_prepare_v2(database, Utf8(sql), -1, out var statement, IntPtr.Zero);
        try
        {
            if (prepared != ResultOk)
                throw new InvalidOperationException($"SQLite query failed with code {prepared}.");
            if (parameter is not null)
                _ = sqlite3_bind_text(statement, 1, Utf8(parameter), -1, Transient);

            int result;
            while ((result = sqlite3_step(statement)) == ResultRow)
                readRow(statement);
            if (result != ResultDone)
                throw new InvalidOperationException($"SQLite read failed with code {result}.");
        }
        finally
        {
            _ = sqlite3_finalize(statement);
        }
    }

    private static string? ReadText(IntPtr statement, int column) =>
        Marshal.PtrToStringUTF8(sqlite3_column_text(statement, column));

    private static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value + '\0');

    private readonly record struct FileStamp(bool Exists, long Length, DateTime LastWriteTimeUtc)
    {
        public static FileStamp Read(string path)
        {
            try
            {
                var file = new FileInfo(path);
                return file.Exists ? new FileStamp(true, file.Length, file.LastWriteTimeUtc) : default;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return default;
            }
        }
    }

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_open_v2(byte[] filename, out IntPtr database, int flags, IntPtr vfs);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_close_v2(IntPtr database);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_busy_timeout(IntPtr database, int milliseconds);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_prepare_v2(
        IntPtr database, byte[] sql, int length, out IntPtr statement, IntPtr tail);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_bind_text(
        IntPtr statement, int index, byte[] value, int length, IntPtr destructor);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_step(IntPtr statement);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_finalize(IntPtr statement);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr sqlite3_column_text(IntPtr statement, int column);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr sqlite3_column_blob(IntPtr statement, int column);

    [DllImport("winsqlite3", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_column_bytes(IntPtr statement, int column);
}