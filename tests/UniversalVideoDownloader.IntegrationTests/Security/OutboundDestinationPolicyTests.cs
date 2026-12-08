using System.Net;

using UniversalVideoDownloader.Infrastructure.Security;

namespace UniversalVideoDownloader.IntegrationTests.Security;

public sealed class OutboundDestinationPolicyTests
{
    [Fact]
    public async Task ResolvePublicAddressesAsync_WhenAllAddressesArePublic_ReturnsAddresses()
    {
        var addresses = new[]
        {
            IPAddress.Parse("8.8.8.8"),
            IPAddress.Parse("2606:4700:4700::1111")
        };
        var policy = new OutboundDestinationPolicy(new StubResolver(addresses));

        var result = await policy.ResolvePublicAddressesAsync("media.example", 443);

        Assert.Equal(addresses, result);
    }

    [Fact]
    public async Task ResolvePublicAddressesAsync_WhenDnsAnswerIsMixed_RejectsDestination()
    {
        var policy = new OutboundDestinationPolicy(new StubResolver(
        [
            IPAddress.Parse("8.8.8.8"),
            IPAddress.Loopback
        ]));

        var result = await policy.ResolvePublicAddressesAsync("media.example", 443);

        Assert.Empty(result);
    }

    [Theory]
    [InlineData("127.0.0.1", 443)]
    [InlineData("169.254.169.254", 80)]
    [InlineData("::1", 443)]
    [InlineData("8.8.8.8", 22)]
    public async Task ResolvePublicAddressesAsync_WhenDestinationIsNotAllowed_ReturnsEmpty(
        string host,
        int port)
    {
        var policy = new OutboundDestinationPolicy(new StubResolver([]));

        var result = await policy.ResolvePublicAddressesAsync(host, port);

        Assert.Empty(result);
    }

    private sealed class StubResolver(IReadOnlyList<IPAddress> addresses) : IHostAddressResolver
    {
        public Task<IReadOnlyList<IPAddress>> ResolveAsync(
            string host,
            CancellationToken cancellationToken = default) => Task.FromResult(addresses);
    }
}