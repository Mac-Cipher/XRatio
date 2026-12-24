using Tmds.DBus.Protocol;

namespace XRatio.Desktop.Platform;

/// <summary>
/// Tells whether the desktop currently shows notification icons. Hiding the
/// window without one would leave no way to open it again.
/// </summary>
internal static class LinuxTrayMonitor
{
    private const string Watcher = "org.kde.StatusNotifierWatcher";
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ProbeInterval = TimeSpan.FromSeconds(3);

    internal static async Task<bool> ProbeAsync(CancellationToken cancellationToken)
    {
        if (DBusAddress.Session is not { Length: > 0 } address)
            return false;

        using var connection = new DBusConnection(address);
        await connection.ConnectAsync().AsTask().WaitAsync(ProbeTimeout, cancellationToken);
        return await connection.CallMethodAsync(
                CreateQuery(connection),
                static (message, _) => message.GetBodyReader().ReadVariantValue().GetBool())
            .WaitAsync(ProbeTimeout, cancellationToken);
    }

    internal static async Task WatchAsync(
        Func<CancellationToken, Task<bool>> probe,
        Action<bool> onChanged,
        CancellationToken cancellationToken,
        TimeSpan? interval = null)
    {
        bool? previous = null;
        try
        {
            while (true)
            {
                bool available;
                try
                {
                    available = await probe(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // No session bus or no watcher service: there is no tray.
                    available = false;
                }

                if (available != previous)
                {
                    previous = available;
                    onChanged(available);
                }
                await Task.Delay(interval ?? ProbeInterval, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static MessageBuffer CreateQuery(DBusConnection connection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(
            Watcher,
            "/StatusNotifierWatcher",
            "org.freedesktop.DBus.Properties",
            "Get",
            "ss");
        writer.WriteString(Watcher);
        writer.WriteString("IsStatusNotifierHostRegistered");
        return writer.CreateMessage();
    }
}
