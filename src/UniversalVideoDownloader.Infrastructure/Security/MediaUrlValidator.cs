using System.Net;
using System.Net.Sockets;

using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Infrastructure.Security;

public sealed class MediaUrlValidator(IHostAddressResolver addressResolver) : IMediaUrlValidator
{
    private static readonly IReadOnlyDictionary<string, MediaPlatform> SupportedRootDomains =
        new Dictionary<string, MediaPlatform>(StringComparer.OrdinalIgnoreCase)
        {
            ["instagram.com"] = MediaPlatform.Instagram,
            ["x.com"] = MediaPlatform.Twitter,
            ["twitter.com"] = MediaPlatform.Twitter,
            ["tiktok.com"] = MediaPlatform.TikTok,
            ["reddit.com"] = MediaPlatform.Reddit,
            ["redd.it"] = MediaPlatform.Reddit,
            ["commons.wikimedia.org"] = MediaPlatform.Wikimedia,
            ["upload.wikimedia.org"] = MediaPlatform.Wikimedia
        };

    public async Task<MediaUrlValidationResult> ValidateAsync(
        string? input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input) ||
            !Uri.TryCreate(input.Trim(), UriKind.Absolute, out var parsedUri))
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.InvalidUrl);
        }

        if (!parsedUri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !parsedUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.UnsupportedScheme);
        }

        if (string.IsNullOrWhiteSpace(parsedUri.Host))
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.InvalidUrl);
        }

        if (!string.IsNullOrEmpty(parsedUri.UserInfo))
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.EmbeddedCredentials);
        }

        if (!parsedUri.IsDefaultPort)
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.UnsupportedPort);
        }

        var host = parsedUri.IdnHost.TrimEnd('.').ToLowerInvariant();

        if (IsKnownLocalHost(host) ||
            (IPAddress.TryParse(host, out var literalAddress) && !IpAddressSafety.IsPublic(literalAddress)))
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.UnsafeDestination);
        }

        var platform = DetectPlatform(host);
        if (platform is null)
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.UnsupportedPlatform);
        }

        IReadOnlyList<IPAddress> addresses;
        try
        {
            addresses = await addressResolver.ResolveAsync(host, cancellationToken);
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException)
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.DnsResolutionFailed);
        }

        if (addresses.Count == 0)
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.DnsResolutionFailed);
        }

        if (addresses.Any(address => !IpAddressSafety.IsPublic(address)))
        {
            return MediaUrlValidationResult.Failure(MediaUrlValidationErrorCodes.UnsafeDestination);
        }

        var normalizedUri = new UriBuilder(parsedUri)
        {
            Host = host,
            Fragment = string.Empty
        }.Uri;

        return MediaUrlValidationResult.Success(new NormalizedMediaUrl(normalizedUri, platform.Value));
    }

    private static MediaPlatform? DetectPlatform(string host)
    {
        foreach (var (rootDomain, platform) in SupportedRootDomains)
        {
            if (host.Equals(rootDomain, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith($".{rootDomain}", StringComparison.OrdinalIgnoreCase))
            {
                return platform;
            }
        }

        return null;
    }

    private static bool IsKnownLocalHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("localhost.localdomain", StringComparison.OrdinalIgnoreCase);
}