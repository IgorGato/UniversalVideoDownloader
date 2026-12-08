using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

using UniversalVideoDownloader.Application.Security;

namespace UniversalVideoDownloader.Infrastructure.Security;

public sealed class LoopbackOutboundProxySessionFactory(
    OutboundDestinationPolicy destinationPolicy) : IOutboundProxySessionFactory
{
    public ValueTask<IOutboundProxySession> StartAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(backlog: 16);
        var endpoint = (IPEndPoint)listener.LocalEndpoint;

        IOutboundProxySession session = new LoopbackOutboundProxySession(
            listener,
            destinationPolicy,
            password,
            endpoint.Port);
        return ValueTask.FromResult(session);
    }

    private sealed class LoopbackOutboundProxySession : IOutboundProxySession
    {
        private const int MaximumHeaderBytes = 16 * 1024;
        private static readonly TimeSpan HeaderTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);

        private readonly TcpListener listener;
        private readonly OutboundDestinationPolicy destinationPolicy;
        private readonly string expectedAuthorization;
        private readonly CancellationTokenSource shutdown = new();
        private readonly ConcurrentDictionary<int, Task> handlers = new();
        private readonly Task acceptLoop;
        private int handlerId;
        private int disposed;

        public LoopbackOutboundProxySession(
            TcpListener listener,
            OutboundDestinationPolicy destinationPolicy,
            string password,
            int port)
        {
            this.listener = listener;
            this.destinationPolicy = destinationPolicy;
            expectedAuthorization = "Basic " + Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"uvd:{password}"));
            ProxyUri = new UriBuilder(Uri.UriSchemeHttp, IPAddress.Loopback.ToString(), port)
            {
                UserName = "uvd",
                Password = password
            }.Uri;
            acceptLoop = AcceptConnectionsAsync();
        }

        public Uri ProxyUri { get; }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
            {
                return;
            }

            shutdown.Cancel();
            listener.Stop();

            await IgnoreCancellationAsync(acceptLoop);
            await Task.WhenAll(handlers.Values.Select(IgnoreCancellationAsync));
            shutdown.Dispose();
        }

        private async Task AcceptConnectionsAsync()
        {
            try
            {
                while (!shutdown.IsCancellationRequested)
                {
                    var client = await listener.AcceptTcpClientAsync(shutdown.Token);
                    var id = Interlocked.Increment(ref handlerId);
                    var handler = HandleClientAsync(client, shutdown.Token);
                    handlers[id] = handler;
                    _ = handler.ContinueWith(
                        completedTask =>
                        {
                            handlers.TryRemove(id, out var removedHandler);
                        },
                        CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);
                }
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
            {
            }
            catch (SocketException) when (shutdown.IsCancellationRequested)
            {
            }
            catch (ObjectDisposedException) when (shutdown.IsCancellationRequested)
            {
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
        {
            using (client)
            {
                try
                {
                    await using var clientStream = client.GetStream();
                    using var headerTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    headerTimeout.CancelAfter(HeaderTimeout);
                    var header = await ReadHeaderAsync(clientStream, headerTimeout.Token);

                    if (!TryParseProxyRequest(header, out var request))
                    {
                        await WriteResponseAsync(clientStream, "400 Bad Request", cancellationToken);
                        return;
                    }

                    if (!FixedTimeEquals(request.Authorization, expectedAuthorization))
                    {
                        await WriteResponseAsync(
                            clientStream,
                            "407 Proxy Authentication Required",
                            cancellationToken,
                            "Proxy-Authenticate: Basic realm=\"UniversalVideoDownloader\"\r\n");
                        return;
                    }

                    var addresses = await destinationPolicy.ResolvePublicAddressesAsync(
                        request.Host,
                        request.Port,
                        cancellationToken);
                    if (addresses.Count == 0)
                    {
                        await WriteResponseAsync(clientStream, "403 Forbidden", cancellationToken);
                        return;
                    }

                    using var upstream = await ConnectAsync(addresses, request.Port, cancellationToken);
                    if (upstream is null)
                    {
                        await WriteResponseAsync(clientStream, "502 Bad Gateway", cancellationToken);
                        return;
                    }

                    await using var upstreamStream = upstream.GetStream();
                    if (request.IsConnect)
                    {
                        await WriteResponseAsync(
                            clientStream,
                            "200 Connection Established",
                            cancellationToken,
                            closeConnection: false);
                    }
                    else
                    {
                        await upstreamStream.WriteAsync(request.ForwardHeader, cancellationToken);
                    }

                    using var relayCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    var upload = RelayAsync(clientStream, upstreamStream, relayCancellation.Token);
                    var download = RelayAsync(upstreamStream, clientStream, relayCancellation.Token);
                    await Task.WhenAny(upload, download);
                    await relayCancellation.CancelAsync();
                    await IgnoreCancellationAsync(Task.WhenAll(upload, download));
                }
                catch (Exception exception) when (
                    exception is IOException or SocketException or OperationCanceledException)
                {
                }
            }
        }

        private static async Task<TcpClient?> ConnectAsync(
            IReadOnlyList<IPAddress> addresses,
            int port,
            CancellationToken cancellationToken)
        {
            foreach (var address in addresses)
            {
                var client = new TcpClient(address.AddressFamily);
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeout.CancelAfter(ConnectTimeout);
                    await client.ConnectAsync(address, port, timeout.Token);
                    return client;
                }
                catch (Exception exception) when (
                    exception is SocketException or OperationCanceledException)
                {
                    client.Dispose();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            return null;
        }

        private static async Task<string> ReadHeaderAsync(
            NetworkStream stream,
            CancellationToken cancellationToken)
        {
            var bytes = new List<byte>(512);
            var buffer = new byte[1];

            while (bytes.Count < MaximumHeaderBytes)
            {
                var read = await stream.ReadAsync(buffer, cancellationToken);
                if (read == 0)
                {
                    break;
                }

                bytes.Add(buffer[0]);
                var count = bytes.Count;
                if (count >= 4 &&
                    bytes[count - 4] == '\r' && bytes[count - 3] == '\n' &&
                    bytes[count - 2] == '\r' && bytes[count - 1] == '\n')
                {
                    return Encoding.ASCII.GetString([.. bytes]);
                }
            }

            return string.Empty;
        }

        private static bool TryParseProxyRequest(string header, out ProxyRequest request)
        {
            request = default!;

            var lines = header.Split("\r\n", StringSplitOptions.None);
            var requestParts = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (requestParts.Length != 3 ||
                !requestParts[2].StartsWith("HTTP/1.", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var authorization = string.Empty;
            foreach (var line in lines.Skip(1))
            {
                var separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    continue;
                }

                if (line[..separator].Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase))
                {
                    authorization = line[(separator + 1)..].Trim();
                    break;
                }
            }

            if (requestParts[0].Equals("CONNECT", StringComparison.OrdinalIgnoreCase))
            {
                if (!Uri.TryCreate($"https://{requestParts[1]}", UriKind.Absolute, out var target) ||
                    string.IsNullOrWhiteSpace(target.Host) ||
                    target.Port is not (80 or 443))
                {
                    return false;
                }

                request = new ProxyRequest(
                    IsConnect: true,
                    target.IdnHost.TrimEnd('.').ToLowerInvariant(),
                    target.Port,
                    authorization,
                    ForwardHeader: []);
                return true;
            }

            if (requestParts[0] is not ("GET" or "HEAD" or "POST") ||
                !Uri.TryCreate(requestParts[1], UriKind.Absolute, out var absoluteTarget) ||
                !absoluteTarget.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                !absoluteTarget.IsDefaultPort ||
                !string.IsNullOrEmpty(absoluteTarget.UserInfo) ||
                string.IsNullOrWhiteSpace(absoluteTarget.Host))
            {
                return false;
            }

            var forwardedHeader = new StringBuilder()
                .Append(requestParts[0])
                .Append(' ')
                .Append(string.IsNullOrEmpty(absoluteTarget.PathAndQuery) ? "/" : absoluteTarget.PathAndQuery)
                .Append(' ')
                .Append(requestParts[2])
                .Append("\r\nHost: ")
                .Append(absoluteTarget.Authority)
                .Append("\r\n");

            foreach (var line in lines.Skip(1))
            {
                var separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    continue;
                }

                var name = line[..separator];
                if (name.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Proxy-Connection", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                forwardedHeader.Append(line).Append("\r\n");
            }

            forwardedHeader.Append("Connection: close\r\n\r\n");
            request = new ProxyRequest(
                IsConnect: false,
                absoluteTarget.IdnHost.TrimEnd('.').ToLowerInvariant(),
                absoluteTarget.Port,
                authorization,
                Encoding.ASCII.GetBytes(forwardedHeader.ToString()));
            return true;
        }

        private static bool FixedTimeEquals(string actual, string expected)
        {
            var actualBytes = Encoding.ASCII.GetBytes(actual);
            var expectedBytes = Encoding.ASCII.GetBytes(expected);
            return actualBytes.Length == expectedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }

        private static async Task WriteResponseAsync(
            NetworkStream stream,
            string status,
            CancellationToken cancellationToken,
            string additionalHeaders = "",
            bool closeConnection = true)
        {
            var connectionHeader = closeConnection ? "Connection: close\r\n" : string.Empty;
            var response = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 {status}\r\n{additionalHeaders}{connectionHeader}\r\n");
            await stream.WriteAsync(response, cancellationToken);
        }

        private static async Task RelayAsync(
            Stream source,
            Stream destination,
            CancellationToken cancellationToken)
        {
            await source.CopyToAsync(destination, 64 * 1024, cancellationToken);
        }

        private static async Task IgnoreCancellationAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception exception) when (
                exception is OperationCanceledException or IOException or SocketException)
            {
            }
        }

        private sealed record ProxyRequest(
            bool IsConnect,
            string Host,
            int Port,
            string Authorization,
            byte[] ForwardHeader);
    }
}