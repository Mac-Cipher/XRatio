using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Avalonia;

namespace XRatio.Desktop.Tests;

/// <summary>
/// Runs every test that creates Avalonia controls on one dedicated thread.
/// Avalonia binds its dispatcher to a single thread, while xUnit may continue on
/// another pool thread after an asynchronous test.
/// </summary>
internal static class AvaloniaTestThread
{
    private static readonly Lazy<BlockingCollection<Action>> Queue = new(Start);

    public static void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        using var completed = new ManualResetEventSlim();
        Queue.Value.Add(() =>
        {
            try
            {
                test();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                completed.Set();
            }
        });
        completed.Wait();
        failure?.Throw();
    }

    private static BlockingCollection<Action> Start()
    {
        var queue = new BlockingCollection<Action>();
        queue.Add(() => AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting());
        var thread = new Thread(() =>
        {
            foreach (var action in queue.GetConsumingEnumerable())
                action();
        })
        {
            IsBackground = true,
            Name = "Avalonia test UI thread"
        };
        if (OperatingSystem.IsWindows())
            thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return queue;
    }
}