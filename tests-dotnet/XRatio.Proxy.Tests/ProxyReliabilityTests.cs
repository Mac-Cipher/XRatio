using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;

namespace XRatio.Proxy.Tests;

public sealed class ProxyReliabilityTests
{
    private const string Announce =
        "GET http://tracker.test/announce?info_hash=abc&downloaded=1&uploaded=1&left=1 HTTP/1.1\r\nHost: tracker.test\r\n\r\n";

    [Fact]
    public async Task RepeatedRestarts_DoNotExhaustConnectionSlots()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var port = ReservePort();
        await using var proxy = new HttpProxyServer(
            new AnnounceTransformer(), () => new XRatioSettings { ListenPort = port });
        for (var restart = 0; restart < 33; restart++)
        {
            await proxy.StartAsync(timeout.Token);
            await proxy.StopAsync();
        }

        await proxy.StartAsync(timeout.Token);

        Assert.StartsWith("HTTP/1.1 400", await SendAsync(port, "BAD\r\n\r\n", timeout.Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CompressedTrackerResponse_UpdatesPeersAndIsForwardedUnchanged()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true))
            gzip.Write("d8:completei3e10:incompletei9e8:intervali60ee"u8);
        var body = compressed.ToArray();
        var transformer = new AnnounceTransformer();
        var port = ReservePort();
        await using var proxy = new HttpProxyServer(
            transformer,
            () => new XRatioSettings { ListenPort = port },
            outboundHandler: new StubHandler(() =>
            {
                var content = new ByteArrayContent(body);
                content.Headers.ContentEncoding.Add("gzip");
                return content;
            }));
        await proxy.StartAsync(timeout.Token);

        var response = await SendAsync(port, Announce, timeout.Token);

        Assert.Equal(9, Assert.Single(transformer.GetSnapshots()).IncompletePeers);
        Assert.Contains("Content-Encoding: gzip", response, StringComparison.Ordinal);
        Assert.EndsWith(Encoding.Latin1.GetString(body), response, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tunnel_DeliversResponseAfterClientHalfClose()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var remote = new TcpListener(IPAddress.Loopback, 0);
        remote.Start();
        var remotePort = ((IPEndPoint)remote.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var peer = await remote.AcceptTcpClientAsync(timeout.Token);
            await using var peerStream = peer.GetStream();
            using var received = new MemoryStream();
            await peerStream.CopyToAsync(received, timeout.Token);
            await Task.Delay(100, timeout.Token);
            await peerStream.WriteAsync(received.ToArray(), timeout.Token);
        }, timeout.Token);
        var port = ReservePort();
        await using var proxy = new HttpProxyServer(
            new AnnounceTransformer(),
            () => new XRatioSettings { ListenPort = port, OnlyTrackerTraffic = false });
        await proxy.StartAsync(timeout.Token);

        try
        {
            var response = await SendAsync(
                port,
                $"CONNECT 127.0.0.1:{remotePort} HTTP/1.1\r\n\r\npayload",
                timeout.Token,
                halfClose: true);

            Assert.EndsWith("\r\n\r\npayload", response, StringComparison.Ordinal);
            await server;
        }
        finally
        {
            remote.Stop();
        }
    }

    internal static async Task<string> SendAsync(
        int port, string request, CancellationToken cancellationToken, bool halfClose = false)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port, cancellationToken);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.Latin1.GetBytes(request), cancellationToken);
        if (halfClose)
            client.Client.Shutdown(SocketShutdown.Send);
        using var response = new MemoryStream();
        await stream.CopyToAsync(response, cancellationToken);
        return Encoding.Latin1.GetString(response.ToArray());
    }

    internal static int ReservePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    internal sealed class StubHandler(Func<HttpContent> content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content() });
    }
}