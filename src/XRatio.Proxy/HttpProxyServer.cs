using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Collections.Concurrent;
using System.Buffers;
using XRatio.Core.Announcements;
using XRatio.Core.Configuration;
using XRatio.Core.Platform;
using XRatio.Core.Simulation;

namespace XRatio.Proxy;

public sealed class HttpProxyServer : IAsyncDisposable
{
    private const int MaximumHeaderBytes = 64 * 1024;
    private const int MaximumTrackerResponseBytes = 4 * 1024 * 1024;
    private const int MaximumOutboundAttempts = 2;
    private const int HeaderReadBufferBytes = 8 * 1024;
    private const int TunnelCopyBufferBytes = 16 * 1024;
    private static readonly TimeSpan DefaultHeaderReadTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DefaultResponseBodyTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan TunnelConnectTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan HalfClosedTunnelTimeout = TimeSpan.FromMinutes(2);
    // Protocols where the server speaks first never send a ClientHello.
    private static readonly TimeSpan TlsProbeTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan UntrustedHttpsReportInterval = TimeSpan.FromMinutes(5);
    private const int MaximumReportedHosts = 256;
    private static readonly TimeSpan AcceptRetryDelay = TimeSpan.FromMilliseconds(100);
    private static readonly byte[] ConnectionEstablishedResponse =
        "HTTP/1.1 200 Connection Established\r\n\r\n"u8.ToArray();
    private static readonly IReadOnlySet<string> ExcludedResponseHeaders =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Content-Length", "Transfer-Encoding", "Connection"
        };
    private static readonly TimeSpan OutboundRetryDelay = TimeSpan.FromMilliseconds(250);
    private readonly AnnounceTransformer _transformer;
    private readonly Func<XRatioSettings> _settings;
    private readonly ICertificateAuthorityService? _certificates;
    private readonly Func<bool> _isPaused;
    private readonly IProxyDebugLogger? _debugLogger;
    private readonly Func<bool> _isDebugLogging;
    private readonly HttpClient _httpClient;
    private readonly TimeSpan _headerReadTimeout;
    private readonly TimeSpan _responseBodyTimeout;
    private readonly SemaphoreSlim _connectionLimit = new(32, 32);
    private readonly ConcurrentDictionary<long, Task> _activeConnections = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _untrustedHttpsReports =
        new(StringComparer.OrdinalIgnoreCase);
    private TcpListener? _listener;
    private CancellationTokenSource? _shutdown;
    private Task? _acceptLoop;
    private long _connectionSequence;

    public HttpProxyServer(
        AnnounceTransformer transformer,
        Func<XRatioSettings> settings,
        ICertificateAuthorityService? certificates = null,
        HttpMessageHandler? outboundHandler = null,
        Func<bool>? isPaused = null,
        IProxyDebugLogger? debugLogger = null,
        Func<bool>? isDebugLogging = null,
        TimeSpan? headerReadTimeout = null,
        TimeSpan? responseBodyTimeout = null)
    {
        _transformer = transformer;
        _settings = settings;
        _certificates = certificates;
        _isPaused = isPaused ?? (() => false);
        _debugLogger = debugLogger;
        _isDebugLogging = isDebugLogging ?? (() => false);
        _headerReadTimeout = headerReadTimeout ?? DefaultHeaderReadTimeout;
        if (_headerReadTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(headerReadTimeout));
        _responseBodyTimeout = responseBodyTimeout ?? DefaultResponseBodyTimeout;
        if (_responseBodyTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(responseBodyTimeout));
        _httpClient = new HttpClient(outboundHandler ?? new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(15)
        })
        {
            Timeout = TimeSpan.FromSeconds(45)
        };
    }

    public event EventHandler<ProxyEvent>? Activity;

    public bool IsRunning => _listener is not null;

    public int BoundPort => (_listener?.LocalEndpoint as IPEndPoint)?.Port ?? 0;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_listener is not null)
            throw new InvalidOperationException("The proxy is already running.");

        var settings = _settings().Validate();
        var address = settings.OnlyLocalConnections ? IPAddress.Loopback : IPAddress.Any;
        var listener = new TcpListener(address, settings.ListenPort);
        CancellationTokenSource? shutdown = null;
        try
        {
            listener.Start(32);
            shutdown = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _listener = listener;
            _shutdown = shutdown;
            _acceptLoop = AcceptLoopAsync(listener, shutdown.Token);
        }
        catch
        {
            shutdown?.Dispose();
            listener.Stop();
            throw;
        }
        PublishActivity(new ProxyEvent(DateTimeOffset.Now, AnnounceDisposition.Forwarded,
            $"Proxy listening on {address}:{BoundPort}."));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        var listener = Interlocked.Exchange(ref _listener, null);
        var shutdown = Interlocked.Exchange(ref _shutdown, null);
        if (listener is null)
        {
            shutdown?.Dispose();
            return;
        }

        if (shutdown is not null)
            await shutdown.CancelAsync();
        listener.Stop();
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop;
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException) when (shutdown?.IsCancellationRequested == true)
            {
            }
            catch (ObjectDisposedException) when (shutdown?.IsCancellationRequested == true)
            {
            }
        }
        var activeConnections = _activeConnections.Values.ToArray();
        if (activeConnections.Length > 0)
            await Task.WhenAll(activeConnections);
        shutdown?.Dispose();
        _acceptLoop = null;
    }

    private async Task AcceptLoopAsync(
        TcpListener listener,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            // Acquire a slot before accepting so a burst of stalled clients is
            // kept in the OS listen backlog instead of becoming one managed
            // task per socket. The handler owns and releases the slot.
            await _connectionLimit.WaitAsync(cancellationToken);
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (SocketException exception) when (!cancellationToken.IsCancellationRequested)
            {
                // A client that resets while still in the backlog, or a brief
                // resource shortage, must not end the loop: the proxy would look
                // active while never accepting another connection.
                _connectionLimit.Release();
                PublishActivity(new ProxyEvent(
                    DateTimeOffset.Now,
                    AnnounceDisposition.RejectedInvalid,
                    $"Connection failed: {DescribeException(exception)}"));
                await Task.Delay(AcceptRetryDelay, cancellationToken);
                continue;
            }
            catch
            {
                // No handler took ownership of the slot (normally a shutdown).
                _connectionLimit.Release();
                throw;
            }

            TrackConnection(client, cancellationToken);
        }
    }

    private void TrackConnection(TcpClient client, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _connectionSequence);
        var task = HandleBoundedAsync(client, cancellationToken);
        if (!_activeConnections.TryAdd(id, task))
        {
            client.Dispose();
            // The handler still owns the semaphore slot and releases it from
            // its finally block. A failed dictionary insertion is not expected
            // with the monotonic connection id, but it must not leak a socket.
            return;
        }
        _ = RemoveCompletedConnectionAsync(id, task);
    }

    private async Task RemoveCompletedConnectionAsync(long id, Task task)
    {
        try
        {
            await task;
        }
        catch (Exception exception)
        {
            PublishActivity(new ProxyEvent(
                DateTimeOffset.Now,
                AnnounceDisposition.RejectedInvalid,
                $"Unexpected connection failure: {DescribeException(exception)}"));
        }
        finally
        {
            _activeConnections.TryRemove(id, out _);
        }
    }

    private async Task HandleBoundedAsync(
        TcpClient client,
        CancellationToken cancellationToken)
    {
        try
        {
            await HandleClientAsync(client, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException)
        {
            PublishActivity(new ProxyEvent(
                DateTimeOffset.Now,
                AnnounceDisposition.RejectedInvalid,
                "Connection header or TLS handshake deadline exceeded."));
        }
        catch (Exception exception) when (exception is IOException or SocketException or HttpRequestException or
                                          TaskCanceledException or AuthenticationException or CryptographicException or
                                          InvalidOperationException or ArgumentException)
        {
            PublishActivity(new ProxyEvent(DateTimeOffset.Now, AnnounceDisposition.RejectedInvalid,
                $"Connection failed: {DescribeException(exception)}"));
        }
        finally
        {
            client.Dispose();
            _connectionLimit.Release();
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        await using var clientStream = new BufferedReadStream(client.GetStream());
        var headerBytes = await ReadHeadersWithTimeoutAsync(clientStream, cancellationToken);
        if (headerBytes is null)
        {
            await WriteErrorAsync(clientStream, 431, "Request Header Fields Too Large", cancellationToken);
            return;
        }
        if (!HasHeaderTerminator(headerBytes))
        {
            await WriteErrorAsync(clientStream, 400, "Incomplete request headers", cancellationToken);
            return;
        }

        var headerText = Encoding.Latin1.GetString(headerBytes);
        var lines = headerText.Split(["\r\n", "\n"], StringSplitOptions.None);
        var firstLine = lines[0].Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (firstLine.Length != 3)
        {
            await WriteErrorAsync(clientStream, 400, "Bad Request", cancellationToken);
            return;
        }

        if (firstLine[0].Equals("CONNECT", StringComparison.OrdinalIgnoreCase))
        {
            await HandleConnectAsync(client, clientStream, firstLine[1], cancellationToken);
            return;
        }

        if (!firstLine[0].Equals("GET", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(firstLine[1], UriKind.Absolute, out var target))
        {
            await WriteErrorAsync(clientStream, 400, "Only absolute-form HTTP GET is supported", cancellationToken);
            return;
        }

        var effectiveSettings = GetEffectiveSettings(client);
        await ForwardHttpRequestAsync(clientStream, lines, target, effectiveSettings, cancellationToken);
    }

    private async Task HandleConnectAsync(
        TcpClient client,
        BufferedReadStream clientStream,
        string authority,
        CancellationToken cancellationToken)
    {
        if (!TryParseAuthority(authority, out var host, out var port))
        {
            await WriteErrorAsync(clientStream, 400, "Invalid CONNECT authority", cancellationToken);
            return;
        }

        var settings = GetEffectiveSettings(client);
        var canIntercept = _certificates is not null && _certificates.Capability.IsSupported;
        var established = false;
        if (port != 443)
        {
            // Private trackers often serve HTTPS on another port, which looks
            // the same as a peer connection until the first bytes arrive.
            // Decide from the TLS ClientHello instead of the port number.
            if (settings.OnlyTrackerTraffic)
            {
                if (!canIntercept)
                {
                    await WriteErrorAsync(clientStream, 403, "Opaque CONNECT blocked in tracker-only mode", cancellationToken);
                    return;
                }
                await WriteEstablishedAsync(clientStream, cancellationToken);
                if (!await StartsWithTlsAsync(clientStream, cancellationToken))
                    return;
            }
            else
            {
                using var remote = await ConnectTunnelAsync(clientStream, host, port, cancellationToken);
                if (remote is null)
                    return;
                await WriteEstablishedAsync(clientStream, cancellationToken);
                if (!canIntercept || !await StartsWithTlsAsync(clientStream, cancellationToken))
                {
                    await TunnelAsync(clientStream, remote, cancellationToken);
                    return;
                }
            }
            established = true;
        }

        if (!canIntercept)
        {
            await WriteErrorAsync(clientStream, 501, "HTTPS interception is unavailable on this platform", cancellationToken);
            return;
        }
        if (!await _certificates!.IsTrustedAsync(cancellationToken))
        {
            ReportUntrustedHttps(host);
            // After "200 Connection Established" the client expects TLS, so an
            // HTTP error would only be noise. Closing is the clear signal.
            if (!established)
                await WriteErrorAsync(clientStream, 503,
                    "XRatio local CA is not trusted; enable HTTPS explicitly in the application", cancellationToken);
            return;
        }

        using var serverCertificate = await _certificates.GetServerCertificateAsync(host, cancellationToken);
        if (!established)
            await WriteEstablishedAsync(clientStream, cancellationToken);

        string? tlsServerName = null;
        using var tlsStream = new SslStream(clientStream, leaveInnerStreamOpen: true);
        using var handshakeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        handshakeTimeout.CancelAfter(_headerReadTimeout);
        await tlsStream.AuthenticateAsServerAsync(
            new SslServerAuthenticationOptions
            {
                ServerCertificateSelectionCallback = (_, serverName) =>
                {
                    tlsServerName = string.IsNullOrWhiteSpace(serverName) ? null : serverName;
                    return serverCertificate;
                },
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            },
            handshakeTimeout.Token);

        await using var decryptedStream = new BufferedReadStream(tlsStream);
        var decryptedHeaders = await ReadHeadersWithTimeoutAsync(decryptedStream, cancellationToken);
        if (decryptedHeaders is null)
            return;
        if (!HasHeaderTerminator(decryptedHeaders))
        {
            await WriteErrorAsync(decryptedStream, 400, "Incomplete request headers", cancellationToken);
            return;
        }
        var lines = Encoding.Latin1.GetString(decryptedHeaders)
            .Split(["\r\n", "\n"], StringSplitOptions.None);
        var firstLine = lines[0].Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (firstLine.Length != 3 ||
            !firstLine[0].Equals("GET", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(firstLine[1], UriKind.RelativeOrAbsolute, out var requestTarget))
        {
            await WriteErrorAsync(decryptedStream, 400, "Only HTTPS GET tracker requests are supported", cancellationToken);
            return;
        }

        if (!TryGetHostHeader(lines, port, out var headerHost))
        {
            await WriteErrorAsync(decryptedStream, 400, "Invalid HTTPS Host header", cancellationToken);
            return;
        }

        var requestHost = SelectLogicalHost(host, headerHost, tlsServerName);
        Uri target;
        if (requestTarget.IsAbsoluteUri)
        {
            if (!requestTarget.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                (!requestTarget.Host.Equals(host, StringComparison.OrdinalIgnoreCase) &&
                 !requestTarget.Host.Equals(requestHost, StringComparison.OrdinalIgnoreCase)) ||
                requestTarget.Port != port)
            {
                await WriteErrorAsync(
                    decryptedStream,
                    400,
                    "HTTPS request target must match the CONNECT authority",
                    cancellationToken);
                return;
            }
            target = BuildHttpsTarget(requestHost, port, requestTarget.PathAndQuery);
        }
        else
        {
            var resource = firstLine[1].StartsWith('/') ? firstLine[1] : "/" + firstLine[1];
            target = BuildHttpsTarget(requestHost, port, resource);
        }
        await ForwardHttpRequestAsync(decryptedStream, lines, target, settings, cancellationToken);
    }

    /// <summary>
    /// Tells the user why their HTTPS trackers fail. Clients retry often, so
    /// each host is reported at most once per interval.
    /// </summary>
    private void ReportUntrustedHttps(string host)
    {
        var now = DateTimeOffset.Now;
        if (_untrustedHttpsReports.TryGetValue(host, out var last) && now - last < UntrustedHttpsReportInterval)
            return;
        if (_untrustedHttpsReports.Count >= MaximumReportedHosts)
            _untrustedHttpsReports.Clear();
        _untrustedHttpsReports[host] = now;
        PublishActivity(new ProxyEvent(
            now,
            AnnounceDisposition.BlockedUntrustedHttps,
            $"HTTPS tracker blocked until the local CA is trusted: {host}",
            new UriBuilder(Uri.UriSchemeHttps, host).Uri));
    }

    private static async Task WriteEstablishedAsync(Stream clientStream, CancellationToken cancellationToken)
    {
        await clientStream.WriteAsync(ConnectionEstablishedResponse, cancellationToken);
        await clientStream.FlushAsync(cancellationToken);
    }

    /// <summary>
    /// Looks at the first bytes without consuming them. Returns false when the
    /// client sends something else, closes, or waits for the server to speak.
    /// </summary>
    private static async Task<bool> StartsWithTlsAsync(
        BufferedReadStream clientStream,
        CancellationToken cancellationToken)
    {
        using var probe = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        probe.CancelAfter(TlsProbeTimeout);
        try
        {
            // TLS record header: handshake (0x16), then major version 3.
            var start = await clientStream.PeekAsync(2, probe.Token);
            return start is [0x16, 0x03];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task ForwardHttpRequestAsync(
        Stream clientStream,
        string[] lines,
        Uri target,
        XRatioSettings effectiveSettings,
        CancellationToken cancellationToken)
    {
        var result = _transformer.Transform(target, effectiveSettings, paused: _isPaused());
        PublishActivity(new ProxyEvent(
            DateTimeOffset.Now, result.Disposition, result.Message, result.Target ?? target, result.InfoHash));
        if (result.Target is null)
        {
            await WriteErrorAsync(clientStream, 403, "Forbidden", cancellationToken);
            return;
        }

        HttpResponseMessage response;
        try
        {
            response = await SendTrackerRequestAsync(
                result.Target,
                lines,
                result.InfoHash is not null,
                cancellationToken);
        }
        catch (Exception exception) when (IsOutboundFailure(exception) &&
                                          !cancellationToken.IsCancellationRequested)
        {
            PublishActivity(new ProxyEvent(
                DateTimeOffset.Now,
                AnnounceDisposition.RejectedInvalid,
                $"Tracker connection failed for {FormatEndpoint(result.Target)}: {DescribeException(exception)}",
                result.Target,
                result.InfoHash));
            await WriteErrorAsync(clientStream, 502, "Tracker connection failed", cancellationToken);
            return;
        }

        using (response)
        {
            byte[] body;
            try
            {
                // HttpClient.Timeout does not cover a streamed body. Without a
                // deadline a stalled tracker would hold a connection slot forever.
                using var bodyTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                bodyTimeout.CancelAfter(_responseBodyTimeout);
                body = await ReadBoundedBodyAsync(response.Content, bodyTimeout.Token);
            }
            catch (Exception exception) when (IsOutboundFailure(exception) &&
                                              !cancellationToken.IsCancellationRequested)
            {
                PublishActivity(new ProxyEvent(
                    DateTimeOffset.Now,
                    AnnounceDisposition.RejectedInvalid,
                    $"Tracker response failed for {FormatEndpoint(result.Target)}: {DescribeException(exception)}",
                    result.Target,
                    result.InfoHash));
                await WriteErrorAsync(clientStream, 502, "Tracker response failed", cancellationToken);
                return;
            }

            if (result.InfoHash is not null)
                _transformer.ObserveTrackerResponse(
                    result.InfoHash,
                    TrackerResponseParser.Parse(DecodeForInspection(body, response.Content.Headers.ContentEncoding)));
            await WriteResponseAsync(clientStream, response, body, cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> SendTrackerRequestAsync(
        Uri target,
        string[] headerLines,
        bool isTrackerRequest,
        CancellationToken cancellationToken)
    {
        Exception? lastException = null;
        // Keep the optional fallback same-origin and limited to tracker
        // announces; TrackerClient performs that validation for us.
        var fallback = isTrackerRequest
            ? TrackerClient.BuildHttpsFallbackUri(target)
            : null;
        var candidate = target;
        for (var candidateIndex = 0; candidateIndex < (fallback is null ? 1 : 2); candidateIndex++)
        {
            for (var attempt = 1; attempt <= MaximumOutboundAttempts; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, candidate);
                CopyRequestHeaders(headerLines, request);
                try
                {
                    return await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken);
                }
                catch (Exception exception) when (IsOutboundFailure(exception) &&
                                                  !cancellationToken.IsCancellationRequested)
                {
                    lastException = exception;
                    if (attempt < MaximumOutboundAttempts)
                        await Task.Delay(OutboundRetryDelay, cancellationToken);
                }
            }

            candidate = fallback!;
        }

        throw lastException ?? new InvalidOperationException("The tracker request ended without a response.");
    }

    private static bool IsOutboundFailure(Exception exception) =>
        exception is HttpRequestException or SocketException or IOException or
        OperationCanceledException or AuthenticationException or CryptographicException or InvalidDataException;

    /// <summary>
    /// Decodes a copy of a compressed tracker body so its peer counts can be
    /// read. The client still receives the original bytes and encoding header.
    /// </summary>
    private static byte[] DecodeForInspection(byte[] body, ICollection<string> encodings)
    {
        if (encodings.Count != 1)
            return body;

        try
        {
            using var source = new MemoryStream(body, writable: false);
            using Stream? decoder = encodings.First().Trim().ToLowerInvariant() switch
            {
                "gzip" or "x-gzip" => new GZipStream(source, CompressionMode.Decompress),
                "deflate" => new ZLibStream(source, CompressionMode.Decompress),
                "br" => new BrotliStream(source, CompressionMode.Decompress),
                _ => null
            };
            if (decoder is null)
                return body;

            using var decoded = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = decoder.Read(buffer)) > 0)
            {
                // Bounded so a small compressed body cannot exhaust memory.
                if (decoded.Length + read > MaximumTrackerResponseBytes)
                    return body;
                decoded.Write(buffer, 0, read);
            }
            return decoded.ToArray();
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or InvalidOperationException)
        {
            return body;
        }
    }

    private static Uri BuildHttpsTarget(string host, int port, string resource)
    {
        var baseUri = new UriBuilder(Uri.UriSchemeHttps, host, port).Uri;
        return new Uri(baseUri, resource.StartsWith('/') ? resource : "/" + resource);
    }

    private static string SelectLogicalHost(
        string authorityHost,
        string? headerHost,
        string? tlsServerName)
    {
        if (!IPAddress.TryParse(authorityHost, out _))
            return authorityHost;

        if (IsDnsHost(headerHost))
            return headerHost!;
        if (IsDnsHost(tlsServerName))
            return tlsServerName!;
        return authorityHost;
    }

    private static bool IsDnsHost(string? host) =>
        !string.IsNullOrWhiteSpace(host) && Uri.CheckHostName(host) == UriHostNameType.Dns;

    private static bool TryGetHostHeader(
        string[] lines,
        int expectedPort,
        out string? host)
    {
        host = null;
        string? value = null;
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':');
            if (colon <= 0 || !line.AsSpan(0, colon).Trim().Equals("Host", StringComparison.OrdinalIgnoreCase))
                continue;
            if (value is not null)
                return false;
            value = line[(colon + 1)..].Trim();
        }

        return value is null || TryParseHostHeader(value, expectedPort, out host);
    }

    private static bool TryParseHostHeader(
        string value,
        int expectedPort,
        out string host)
    {
        host = string.Empty;
        if (value.Length == 0 || ContainsWhitespace(value.AsSpan()) ||
            !Uri.TryCreate($"https://{value}", UriKind.Absolute, out var parsed) ||
            parsed.UserInfo.Length > 0 ||
            parsed.AbsolutePath != "/" ||
            parsed.Query.Length > 0 ||
            parsed.Fragment.Length > 0 ||
            parsed.Port != expectedPort ||
            Uri.CheckHostName(parsed.Host) == UriHostNameType.Unknown)
        {
            return false;
        }

        host = parsed.Host;
        return true;
    }

    private static bool ContainsWhitespace(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character))
                return true;
        }

        return false;
    }

    private static string FormatEndpoint(Uri target)
    {
        var host = target.Host.Contains(':')
            ? $"[{target.Host}]"
            : target.Host;
        return target.IsDefaultPort ? host : $"{host}:{target.Port}";
    }

    private static string DescribeException(Exception exception)
    {
        var messages = new List<string>();
        var current = exception;
        for (var depth = 0; current is not null && depth < 4; depth++, current = current.InnerException)
        {
            var message = current.Message.Trim().Replace('\r', ' ').Replace('\n', ' ');
            if (message.Length == 0)
                continue;
            messages.Add($"{current.GetType().Name}: {message}");
        }

        return messages.Count == 0
            ? exception.GetType().Name
            : string.Join(" -> ", messages);
    }

    private XRatioSettings GetEffectiveSettings(TcpClient client)
    {
        var effectiveSettings = _settings();
        if (client.Client.RemoteEndPoint is IPEndPoint remote && !IPAddress.IsLoopback(remote.Address))
            effectiveSettings = effectiveSettings with { OnlyTrackerTraffic = true };
        return effectiveSettings;
    }

    private static bool TryParseAuthority(string authority, out string host, out int port)
    {
        host = string.Empty;
        port = 0;
        string portText;
        if (authority.Length > 0 && authority[0] == '[')
        {
            var closingBracket = authority.IndexOf(']');
            if (closingBracket <= 1 ||
                closingBracket + 1 >= authority.Length ||
                authority[closingBracket + 1] != ':' ||
                !IPAddress.TryParse(authority[1..closingBracket], out var address) ||
                address.AddressFamily != AddressFamily.InterNetworkV6)
                return false;
            host = authority[1..closingBracket];
            portText = authority[(closingBracket + 2)..];
        }
        else
        {
            var colon = authority.LastIndexOf(':');
            if (colon <= 0 || authority.AsSpan(0, colon).Contains(':'))
                return false;
            host = authority[..colon];
            portText = authority[(colon + 1)..];
            if (ContainsInvalidAuthorityHostCharacter(host.AsSpan()) ||
                Uri.CheckHostName(host) == UriHostNameType.Unknown)
                return false;
        }

        if (portText.Length == 0 ||
            !ContainsOnlyDigits(portText.AsSpan()) ||
            !int.TryParse(portText, out port) ||
            port is < 1 or > 65535)
        {
            host = string.Empty;
            port = 0;
            return false;
        }
        return true;
    }

    private static bool ContainsInvalidAuthorityHostCharacter(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (char.IsWhiteSpace(character) || character is '/' or '\\' or '@' or '?' or '#')
                return true;
        }

        return false;
    }

    private static bool ContainsOnlyDigits(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (character is < '0' or > '9')
                return false;
        }

        return true;
    }

    private static bool HasHeaderTerminator(ReadOnlySpan<byte> headers) =>
        headers.EndsWith("\r\n\r\n"u8) || headers.EndsWith("\n\n"u8);

    private static async Task<TcpClient?> ConnectTunnelAsync(
        Stream clientStream,
        string host,
        int port,
        CancellationToken cancellationToken)
    {
        var remote = new TcpClient();
        try
        {
            using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectTimeout.CancelAfter(TunnelConnectTimeout);
            await remote.ConnectAsync(host, port, connectTimeout.Token);
            return remote;
        }
        catch (Exception exception)
        {
            remote.Dispose();
            if (exception is not (SocketException or OperationCanceledException) ||
                cancellationToken.IsCancellationRequested)
                throw;
            await WriteErrorAsync(clientStream, 502, "Tunnel connection failed", cancellationToken);
            return null;
        }
    }

    private static async Task TunnelAsync(
        Stream clientStream,
        TcpClient remote,
        CancellationToken cancellationToken)
    {
        await using var remoteStream = remote.GetStream();
        using var tunnelCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var outbound = PumpClientToRemoteAsync(clientStream, remoteStream, remote.Client, tunnelCancellation.Token);
        var inbound = remoteStream.CopyToAsync(clientStream, TunnelCopyBufferBytes, tunnelCancellation.Token);
        try
        {
            // A client may close its sending side and still wait for the reply,
            // so only a completed response or a failure ends the tunnel.
            var first = await Task.WhenAny(outbound, inbound);
            await first;
            if (first == outbound)
            {
                // The reply is bounded so a silent peer cannot keep the slot.
                tunnelCancellation.CancelAfter(HalfClosedTunnelTimeout);
                await inbound;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            // Observe both directions so neither outlives the pooled streams.
            await tunnelCancellation.CancelAsync();
            try
            {
                await Task.WhenAll(outbound, inbound);
            }
            catch (Exception exception) when (
                exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private static async Task PumpClientToRemoteAsync(
        Stream clientStream,
        Stream remoteStream,
        Socket remoteSocket,
        CancellationToken cancellationToken)
    {
        await clientStream.CopyToAsync(remoteStream, TunnelCopyBufferBytes, cancellationToken);
        remoteSocket.Shutdown(SocketShutdown.Send);
    }

    private static void CopyRequestHeaders(string[] lines, HttpRequestMessage request)
    {
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;
            var name = line.AsSpan(0, colon).Trim();
            if (!IsForwardedRequestHeader(name))
                continue;
            request.Headers.TryAddWithoutValidation(
                name.ToString(),
                line[(colon + 1)..].Trim());
        }
        request.Headers.ConnectionClose = true;
    }

    private static bool IsForwardedRequestHeader(ReadOnlySpan<char> name) =>
        name.Equals("Accept", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("User-Agent", StringComparison.OrdinalIgnoreCase);

    private static async Task<byte[]?> ReadHeadersAsync(
        BufferedReadStream stream,
        CancellationToken cancellationToken)
    {
        var header = ArrayPool<byte>.Shared.Rent(HeaderReadBufferBytes);
        var readBuffer = ArrayPool<byte>.Shared.Rent(HeaderReadBufferBytes);
        var length = 0;
        var state = 0;
        var previousWasLineFeed = false;
        try
        {
            while (true)
            {
                var read = await stream.ReadAsync(
                    readBuffer.AsMemory(0, HeaderReadBufferBytes),
                    cancellationToken);
                if (read == 0)
                    return CopyHeader(header, length);

                for (var i = 0; i < read; i++)
                {
                    if (length >= MaximumHeaderBytes)
                        return null;

                    if (length == header.Length)
                        header = GrowBuffer(header, length);
                    var current = readBuffer[i];
                    header[length++] = current;

                    var complete = current == '\n' &&
                                   (previousWasLineFeed || state == 3);
                    if (complete)
                    {
                        var remaining = read - i - 1;
                        if (remaining > 0)
                            stream.PushBack(readBuffer.AsSpan(i + 1, remaining));
                        return CopyHeader(header, length);
                    }

                    if (current == '\n')
                    {
                        previousWasLineFeed = true;
                        state = state == 1 ? 2 : 0;
                    }
                    else
                    {
                        previousWasLineFeed = false;
                        state = current == '\r'
                            ? state == 2 ? 3 : 1
                            : 0;
                    }
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(readBuffer);
            ArrayPool<byte>.Shared.Return(header);
        }
    }

    private static byte[]? CopyHeader(byte[] buffer, int length) =>
        length == 0 ? [] : buffer.AsSpan(0, length).ToArray();

    private static byte[] GrowBuffer(byte[] buffer, int length)
    {
        var requested = Math.Min(MaximumHeaderBytes, buffer.Length * 2);
        var replacement = ArrayPool<byte>.Shared.Rent(requested);
        buffer.AsSpan(0, length).CopyTo(replacement);
        ArrayPool<byte>.Shared.Return(buffer);
        return replacement;
    }

    private async Task<byte[]?> ReadHeadersWithTimeoutAsync(
        BufferedReadStream stream,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_headerReadTimeout);
        return await ReadHeadersAsync(stream, timeout.Token);
    }

    private static async Task<byte[]> ReadBoundedBodyAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > MaximumTrackerResponseBytes)
            throw new InvalidDataException("Tracker response exceeds 4 MiB.");
        await using var source = await content.ReadAsStreamAsync(cancellationToken);
        var contentLength = content.Headers.ContentLength;
        var capacity = contentLength is > 0 and <= MaximumTrackerResponseBytes
            ? (int)contentLength.Value
            : 0;
        using var destination = new MemoryStream(capacity);
        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        var length = 0;
        try
        {
            while (true)
            {
                var read = await source.ReadAsync(buffer.AsMemory(0, 16 * 1024), cancellationToken);
                if (read == 0)
                    return destination.ToArray();
                if (length > MaximumTrackerResponseBytes - read)
                    throw new InvalidDataException("Tracker response exceeds 4 MiB.");
                destination.Write(buffer, 0, read);
                length += read;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task WriteResponseAsync(
        Stream destination,
        HttpResponseMessage response,
        byte[] body,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.Append("HTTP/1.1 ").Append((int)response.StatusCode).Append(' ')
            .Append(response.ReasonPhrase).Append("\r\n");
        AppendHeaders(builder, response.Headers);
        AppendHeaders(builder, response.Content.Headers, excluded: ExcludedResponseHeaders);
        builder.Append("Content-Length: ").Append(body.Length).Append("\r\nConnection: close\r\n\r\n");
        await destination.WriteAsync(Encoding.Latin1.GetBytes(builder.ToString()), cancellationToken);
        await destination.WriteAsync(body, cancellationToken);
    }

    private static void AppendHeaders(
        StringBuilder builder,
        HttpHeaders headers,
        IReadOnlySet<string>? excluded = null)
    {
        foreach (var header in headers)
        {
            if (excluded?.Contains(header.Key) == true ||
                header.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Connection", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var value in header.Value)
                builder.Append(header.Key).Append(": ").Append(value).Append("\r\n");
        }
    }

    private void PublishActivity(ProxyEvent activity)
    {
        if (_debugLogger is not null)
        {
            try
            {
                if (_isDebugLogging())
                {
                    var target = activity.Target is null ? string.Empty : $" target={FormatTargetForLog(activity.Target)}";
                    _debugLogger.Write(
                        ProxyDebugRedactor.RedactSensitive(
                            $"{activity.Disposition}: {activity.Message}{target}"));
                }
            }
            catch (Exception)
            {
                // A diagnostic sink must never interfere with proxy traffic.
            }
        }

        Activity?.Invoke(this, activity);
    }

    private static string FormatTargetForLog(Uri target)
    {
        var authority = target.IsDefaultPort ? target.Host : $"{target.Host}:{target.Port}";
        var namesOnly = target.Query.Length == 0
            ? target.AbsolutePath
            : target.AbsolutePath + "?" + string.Join('&', target.Query[1..]
                .Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(pair => pair.Split('=', 2)[0] + "=<redacted>"));
        return $"{target.Scheme}://{authority}{namesOnly}";
    }

    private static async Task WriteErrorAsync(
        Stream stream,
        int status,
        string reason,
        CancellationToken cancellationToken)
    {
        var safeReason = reason.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
        var body = Encoding.UTF8.GetBytes(safeReason);
        var header = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status} {safeReason}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(body, cancellationToken);
    }

    /// <summary>
    /// Keeps bytes read past the end of a header available to the next protocol
    /// layer. This lets the header scanner use normal-sized reads without
    /// consuming the first TLS record after CONNECT.
    /// </summary>
    private sealed class BufferedReadStream : Stream
    {
        private readonly Stream _inner;
        private byte[]? _pending;
        private int _pendingOffset;
        private int _pendingCount;
        private bool _disposed;

        public BufferedReadStream(Stream inner)
        {
            _inner = inner;
        }

        public void PushBack(ReadOnlySpan<byte> bytes)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (bytes.IsEmpty)
                return;

            var required = checked(_pendingCount + bytes.Length);
            if (_pending is null || _pending.Length < required)
            {
                var replacement = ArrayPool<byte>.Shared.Rent(
                    Math.Max(HeaderReadBufferBytes, required));
                bytes.CopyTo(replacement);
                if (_pendingCount > 0)
                    _pending.AsSpan(_pendingOffset, _pendingCount)
                        .CopyTo(replacement.AsSpan(bytes.Length));
                ReturnPendingBuffer();
                _pending = replacement;
                _pendingOffset = 0;
                _pendingCount = required;
                return;
            }

            if (_pendingOffset > 0 &&
                _pendingOffset + _pendingCount + bytes.Length <= _pending.Length)
            {
                _pending.AsSpan(_pendingOffset, _pendingCount)
                    .CopyTo(_pending.AsSpan(_pendingOffset + bytes.Length));
                bytes.CopyTo(_pending.AsSpan(_pendingOffset));
                _pendingCount = required;
                return;
            }

            // The common path has no pending bytes. If a caller pushes back
            // while bytes are already buffered, compact into the beginning.
            _pending.AsSpan(_pendingOffset, _pendingCount)
                .CopyTo(_pending.AsSpan(bytes.Length));
            bytes.CopyTo(_pending);
            _pendingOffset = 0;
            _pendingCount = required;
        }

        /// <summary>
        /// Returns up to <paramref name="count"/> upcoming bytes and keeps them
        /// readable. Cancelling a wait never loses data that already arrived.
        /// </summary>
        public async ValueTask<byte[]> PeekAsync(int count, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            while (_pendingCount < count)
            {
                // A zero-byte read waits for data without consuming it.
                if (await _inner.ReadAsync(Memory<byte>.Empty, cancellationToken) != 0)
                    break;
                var chunk = new byte[count - _pendingCount];
                var read = await _inner.ReadAsync(chunk, cancellationToken);
                if (read == 0)
                    break;
                var known = _pendingCount == 0
                    ? []
                    : _pending.AsSpan(_pendingOffset, _pendingCount).ToArray();
                ReturnPendingBuffer();
                PushBack([.. known, .. chunk.AsSpan(0, read)]);
            }
            return _pendingCount == 0
                ? []
                : _pending.AsSpan(_pendingOffset, Math.Min(count, _pendingCount)).ToArray();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_pendingCount == 0)
                return await _inner.ReadAsync(buffer, cancellationToken);

            var count = Math.Min(buffer.Length, _pendingCount);
            _pending!.AsMemory(_pendingOffset, count).CopyTo(buffer);
            _pendingOffset += count;
            _pendingCount -= count;
            if (_pendingCount == 0)
                ReturnPendingBuffer();
            return count;
        }

        public override int Read(Span<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_pendingCount == 0)
                return _inner.Read(buffer);

            var count = Math.Min(buffer.Length, _pendingCount);
            _pending.AsSpan(_pendingOffset, count).CopyTo(buffer);
            _pendingOffset += count;
            _pendingCount -= count;
            if (_pendingCount == 0)
                ReturnPendingBuffer();
            return count;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            _inner.WriteAsync(buffer, cancellationToken);

        public override void Write(ReadOnlySpan<byte> buffer) => _inner.Write(buffer);

        public override void Write(byte[] buffer, int offset, int count) =>
            _inner.Write(buffer, offset, count);

        public override void Flush() => _inner.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) =>
            _inner.FlushAsync(cancellationToken);

        public override int ReadByte()
        {
            Span<byte> buffer = stackalloc byte[1];
            return Read(buffer) == 0 ? -1 : buffer[0];
        }

        public override void WriteByte(byte value) => _inner.WriteByte(value);

        public override long Seek(long offset, SeekOrigin origin) =>
            _inner.Seek(offset, origin);

        public override void SetLength(long value) => _inner.SetLength(value);

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override long Length => _inner.Length;

        public override bool CanRead => !_disposed && _inner.CanRead;

        public override bool CanSeek => !_disposed && _inner.CanSeek;

        public override bool CanWrite => !_disposed && _inner.CanWrite;

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;
                ReturnPendingBuffer();
            }
            base.Dispose(disposing);
        }

        private void ReturnPendingBuffer()
        {
            if (_pending is null)
                return;
            ArrayPool<byte>.Shared.Return(_pending);
            _pending = null;
            _pendingOffset = 0;
            _pendingCount = 0;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _httpClient.Dispose();
        _connectionLimit.Dispose();
    }
}

