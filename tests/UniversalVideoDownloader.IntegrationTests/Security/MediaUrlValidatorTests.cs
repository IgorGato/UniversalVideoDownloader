using System.Net;
using System.Net.Sockets;

using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Domain.Media;
using UniversalVideoDownloader.Infrastructure.Security;

namespace UniversalVideoDownloader.IntegrationTests.Security;

public sealed class MediaUrlValidatorTests
{
    [Fact]
    public async Task ValidateAsync_NormalizesSupportedPublicUrl()
    {
        var validator = CreateValidator(IPAddress.Parse("104.244.42.1"));

        var result = await validator.ValidateAsync(
            "  https://X.com/user/status/123?lang=pt#fragment  ",
            CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal(MediaPlatform.Twitter, result.MediaUrl?.Platform);
        Assert.Equal("https://x.com/user/status/123?lang=pt", result.MediaUrl?.Uri.AbsoluteUri);
    }

    [Fact]
    public async Task ValidateAsync_AcceptsAllowlistedWikimediaFixtureHost()
    {
        var validator = CreateValidator(IPAddress.Parse("208.80.154.240"));

        var result = await validator.ValidateAsync(
            "https://upload.wikimedia.org/wikipedia/commons/test.webm",
            CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal(MediaPlatform.Wikimedia, result.MediaUrl?.Platform);
    }

    [Theory]
    [InlineData(null, MediaUrlValidationErrorCodes.InvalidUrl)]
    [InlineData("", MediaUrlValidationErrorCodes.InvalidUrl)]
    [InlineData("not-a-url", MediaUrlValidationErrorCodes.InvalidUrl)]
    [InlineData("file:///etc/passwd", MediaUrlValidationErrorCodes.UnsupportedScheme)]
    [InlineData("ftp://instagram.com/video", MediaUrlValidationErrorCodes.UnsupportedScheme)]
    [InlineData("https://user:password@instagram.com/video", MediaUrlValidationErrorCodes.EmbeddedCredentials)]
    [InlineData("https://instagram.com:8443/video", MediaUrlValidationErrorCodes.UnsupportedPort)]
    [InlineData("https://example.com/video", MediaUrlValidationErrorCodes.UnsupportedPlatform)]
    [InlineData("http://127.0.0.1/video", MediaUrlValidationErrorCodes.UnsafeDestination)]
    [InlineData("http://[::1]/video", MediaUrlValidationErrorCodes.UnsafeDestination)]
    [InlineData("http://localhost/video", MediaUrlValidationErrorCodes.UnsafeDestination)]
    public async Task ValidateAsync_RejectsInvalidInput(string? input, string expectedErrorCode)
    {
        var validator = CreateValidator(IPAddress.Parse("104.244.42.1"));

        var result = await validator.ValidateAsync(input, CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Equal(expectedErrorCode, result.ErrorCode);
    }

    [Theory]
    [InlineData("10.0.0.1")]
    [InlineData("100.64.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("172.16.0.1")]
    [InlineData("192.168.1.1")]
    [InlineData("198.18.0.1")]
    [InlineData("203.0.113.1")]
    [InlineData("fc00::1")]
    [InlineData("fe80::1")]
    [InlineData("2001:db8::1")]
    public async Task ValidateAsync_RejectsSupportedHostResolvingToNonPublicAddress(string address)
    {
        var validator = CreateValidator(IPAddress.Parse(address));

        var result = await validator.ValidateAsync("https://instagram.com/p/123", CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Equal(MediaUrlValidationErrorCodes.UnsafeDestination, result.ErrorCode);
    }

    [Fact]
    public async Task ValidateAsync_RejectsMixedPublicAndPrivateDnsAnswers()
    {
        var validator = CreateValidator(
            IPAddress.Parse("157.240.10.1"),
            IPAddress.Parse("127.0.0.1"));

        var result = await validator.ValidateAsync("https://instagram.com/p/123", CancellationToken.None);

        Assert.Equal(MediaUrlValidationErrorCodes.UnsafeDestination, result.ErrorCode);
    }

    [Fact]
    public async Task ValidateAsync_ReturnsDnsError_WhenResolutionFails()
    {
        var validator = new MediaUrlValidator(new FailingHostAddressResolver());

        var result = await validator.ValidateAsync("https://reddit.com/r/test", CancellationToken.None);

        Assert.Equal(MediaUrlValidationErrorCodes.DnsResolutionFailed, result.ErrorCode);
    }

    private static MediaUrlValidator CreateValidator(params IPAddress[] addresses) =>
        new(new StubHostAddressResolver(addresses));

    private sealed class StubHostAddressResolver(IReadOnlyList<IPAddress> addresses) : IHostAddressResolver
    {
        public Task<IReadOnlyList<IPAddress>> ResolveAsync(
            string host,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(addresses);
    }

    private sealed class FailingHostAddressResolver : IHostAddressResolver
    {
        public Task<IReadOnlyList<IPAddress>> ResolveAsync(
            string host,
            CancellationToken cancellationToken = default) =>
            throw new SocketException((int)SocketError.HostNotFound);
    }
}