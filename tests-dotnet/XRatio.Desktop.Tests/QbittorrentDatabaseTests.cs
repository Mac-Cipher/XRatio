using System.Runtime.InteropServices;
using System.Text;

namespace XRatio.Desktop.Tests;

public sealed class QbittorrentDatabaseTests
{
    // Same table and column names as qBittorrent's DBResumeDataStorage.
    private const string Schema =
        "CREATE TABLE torrents (id INTEGER PRIMARY KEY, torrent_id BLOB NOT NULL UNIQUE, name TEXT, metadata BLOB);";

    static QbittorrentDatabaseTests() =>
        QbittorrentDatabase.UseSystemSqlite(typeof(QbittorrentDatabaseTests).Assembly);

    [Fact]
    public void Names_AreReadFromTheClientDatabaseWithoutChangingIt()
    {
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var path = Path.Combine(directory.FullPath, QbittorrentDatabase.FileName);
        var metadata = Encoding.ASCII.GetBytes("d4:infod4:name9:from-infoee");
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData("d4:name9:from-infoe"u8));
        var other = new string('b', 40);
        Execute(path, Schema +
            $"INSERT INTO torrents (torrent_id, name, metadata) VALUES ('{hash.ToLowerInvariant()}', '', x'{Convert.ToHexString(metadata)}');" +
            $"INSERT INTO torrents (torrent_id, name, metadata) VALUES ('{other}', 'Renommé par l''utilisateur', NULL);");
        var before = File.ReadAllBytes(path);
        var catalog = new TorrentNameCatalog([], [path]);

        Assert.True(catalog.Refresh(force: true));

        Assert.Equal("from-info", catalog.Resolve(hash));
        Assert.Equal("Renommé par l'utilisateur", catalog.Resolve(other.ToUpperInvariant()));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(directory.FullPath));

        Execute(path, $"UPDATE torrents SET name = 'Nouveau nom, plus long que le précédent' WHERE torrent_id = '{other}';");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
        Assert.True(catalog.Refresh(force: true));
        Assert.StartsWith("Nouveau nom", catalog.Resolve(other));
    }

    [Fact]
    public void Names_AreReadWhileTheClientKeepsTheDatabaseOpen()
    {
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var path = Path.Combine(directory.FullPath, QbittorrentDatabase.FileName);
        var id = new string('c', 40);
        Assert.Equal(0, sqlite3_open16(path, out var client));
        try
        {
            Execute(client, "PRAGMA journal_mode = WAL;" + Schema +
                $"INSERT INTO torrents (torrent_id, name) VALUES ('{id}', 'en cours');");

            var catalog = new TorrentNameCatalog([], [path]);
            catalog.Refresh(force: true);

            Assert.Equal("en cours", catalog.Resolve(id));
        }
        finally
        {
            sqlite3_close_v2(client);
        }
    }

    [Fact]
    public void UnreadableDatabase_IsIgnored()
    {
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var path = Path.Combine(directory.FullPath, QbittorrentDatabase.FileName);
        File.WriteAllText(path, "not a database");

        Assert.False(new TorrentNameCatalog([], [path]).Refresh(force: true));
    }

    private static void Execute(string path, string sql)
    {
        Assert.Equal(0, sqlite3_open16(path, out var database));
        try
        {
            Execute(database, sql);
        }
        finally
        {
            sqlite3_close_v2(database);
        }
    }

    private static void Execute(IntPtr database, string sql) =>
        Assert.Equal(0, sqlite3_exec(database, Encoding.UTF8.GetBytes(sql + '\0'), 0, 0, 0));

    [DllImport("winsqlite3", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int sqlite3_open16(string filename, out IntPtr database);

    [DllImport("winsqlite3", ExactSpelling = true)]
    private static extern int sqlite3_exec(IntPtr database, byte[] sql, IntPtr callback, IntPtr state, IntPtr error);

    [DllImport("winsqlite3", ExactSpelling = true)]
    private static extern int sqlite3_close_v2(IntPtr database);
}