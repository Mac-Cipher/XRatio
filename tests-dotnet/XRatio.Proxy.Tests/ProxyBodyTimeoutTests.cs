using System.IO.Pipelines;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;

namespace XRatio.Proxy.Tests;

public sealed class ProxyBodyTimeoutTests
{
    [Fact]
    public async Task StalledTrackerBody_ReturnsBadGateway()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var stalled = new Pipe();
        var port = ProxyReliabilityTests.ReservePort();
        await using var proxy = new HttpProxyServer(
            new AnnounceTransformer(),
            () => new XRatioSettings { ListenPort = port },
            outboundHandler: new ProxyReliabilityTests.StubHandler(
                () => new StreamContent(stalled.Reader.AsStream())),
            responseBodyTimeout: TimeSpan.FromMilliseconds(200));
        await proxy.StartAsync(timeout.Token);

        var response = await ProxyReliabilityTests.SendAsync(
            port,
            "GET http://tracker.test/announce?info_hash=abc&downloaded=1&uploaded=1&left=1 HTTP/1.1\r\n\r\n",
            timeout.Token);

        Assert.StartsWith("HTTP/1.1 502", response, StringComparison.Ordinal);
    }
}