using System.Net;
using System.Net.Sockets;
using System.Text;

using UniversalVideoDownloader.Infrastructure.Security;

namespace UniversalVideoDownloader.IntegrationTests.Security;

public sealed class LoopbackOutboundProxySessionFactoryTests
{
    [Fact]
    public async Task ConnectWithoutCredentials_IsRejected()
    {
        var resolver = new CountingResolver([IPAddress.Loopback]);
        var factory = new LoopbackOutboundProxySessionFactory(
            new OutboundDestinationPolicy(resolver));
        await using var session = await factory.StartAsync();

        var response = await SendRequestAsync(
            session.ProxyUri,
            "CONNECT media.example:443 HTTP/1.1",
            authorization: null);

        Assert.StartsWith("HTTP/1.1 407", response, StringComparison.Ordinal);
        Assert.Equal(0, resolver.CallCount);
    }

    [Fact]
    public async Task ConnectToPrivateDnsAnswer_IsRejectedAfterAuthentication()
    {
        var resolver = new CountingResolver([IPAddress.Loopback]);
        var factory = new LoopbackOutboundProxySessionFactory(
            new OutboundDestinationPolicy(resolver));
        await using var session = await factory.StartAsync();
        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(Uri.UnescapeDataString(session.ProxyUri.UserInfo)));

        var response = await SendRequestAsync(
            session.ProxyUri,
            "CONNECT media.example:443 HTTP/1.1",
            $"Basic {credentials}");

        Assert.StartsWith("HTTP/1.1 403", response, StringComparison.Ordinal);
        Assert.Equal(1, resolver.CallCount);
    }

    [Fact]
    public async Task PlainHttpRequestToPrivateDnsAnswer_IsRejectedAfterAuthentication()
    {
        var resolver = new CountingResolver([IPAddress.Parse("169.254.169.254")]);
        var factory = new LoopbackOutboundProxySessionFactory(
            new OutboundDestinationPolicy(resolver));
        await using var session = await factory.StartAsync();
        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(Uri.UnescapeDataString(session.ProxyUri.UserInfo)));

        var response = await SendRequestAsync(
            session.ProxyUri,
            "GET http://media.example/resource HTTP/1.1",
            $"Basic {credentials}");

        Assert.StartsWith("HTTP/1.1 403", response, StringComparison.Ordinal);
        Assert.Equal(1, resolver.CallCount);
    }

    private static async Task<string> SendRequestAsync(
        Uri proxyUri,
        string requestLine,
        string? authorization)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(proxyUri.Host, proxyUri.Port);
        await using var stream = client.GetStream();
        var authorizationHeader = authorization is null
            ? string.Empty
            : $"Proxy-Authorization: {authorization}\r\n";
        var request = Encoding.ASCII.GetBytes(
            $"{requestLine}\r\nHost: media.example\r\n{authorizationHeader}\r\n");
        await stream.WriteAsync(request);

        using var reader = new StreamReader(stream, Encoding.ASCII);
        return await reader.ReadToEndAsync();
    }

    private sealed class CountingResolver(IReadOnlyList<IPAddress> addresses) : IHostAddressResolver
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<IPAddress>> ResolveAsync(
            string host,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(addresses);
        }
    }
}