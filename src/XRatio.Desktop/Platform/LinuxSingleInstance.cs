using System.Net.Sockets;
using System.Runtime.Versioning;

namespace XRatio.Desktop.Platform;

/// <summary>
/// Allows one process per profile. A second launch asks the first one to show
/// its window through a socket in the profile, then exits.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxSingleInstance : IDisposable
{
    private const string LockFileName = "instance.lock";
    private const string SocketFileName = "instance.sock";
    private const int ActivationAttempts = 10;
    private readonly FileStream? _lock;
    private readonly Socket? _listener;

    private LinuxSingleInstance(FileStream? lockFile, Socket? listener)
    {
        _lock = lockFile;
        _listener = listener;
    }

    /// <summary>Returns null when another process already runs with this profile.</summary>
    public static LinuxSingleInstance? TryAcquire(string profileDirectory)
    {
        var socketPath = Path.Combine(profileDirectory, SocketFileName);
        FileStream lockFile;
        try
        {
            Directory.CreateDirectory(profileDirectory);
            // On Linux this takes an advisory lock that ends with the process.
            lockFile = new FileStream(
                Path.Combine(profileDirectory, LockFileName),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // When no other instance answers, the profile itself is the problem.
            // Start anyway so the window can report it.
            return TryActivate(socketPath) ? null : new LinuxSingleInstance(null, null);
        }

        return new LinuxSingleInstance(lockFile, TryListen(socketPath));
    }

    public void StartListening(Action activate)
    {
        if (_listener is null)
            return;
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    using var request = await _listener.AcceptAsync();
                }
                catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
                {
                    return;
                }
                activate();
            }
        });
    }

    public void Dispose()
    {
        _listener?.Dispose();
        _lock?.Dispose();
    }

    private static Socket? TryListen(string path)
    {
        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            // The lock is held, so a remaining socket file belongs to a crash.
            File.Delete(path);
            listener.Bind(new UnixDomainSocketEndPoint(path));
            listener.Listen(4);
            return listener;
        }
        catch (Exception exception) when (exception is SocketException or IOException or
                                              UnauthorizedAccessException or ArgumentException)
        {
            listener.Dispose();
            return null;
        }
    }

    private static bool TryActivate(string path)
    {
        for (var attempt = 0; attempt < ActivationAttempts; attempt++)
        {
            try
            {
                using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                client.Connect(new UnixDomainSocketEndPoint(path));
                return true;
            }
            catch (SocketException)
            {
                // The first process may still be starting.
                Thread.Sleep(100);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
        return false;
    }
}
