using System.Net;
using System.Net.Sockets;

namespace UniversalVideoDownloader.Infrastructure.Security;

public sealed class OutboundDestinationPolicy(IHostAddressResolver addressResolver)
{
    public async Task<IReadOnlyList<IPAddress>> ResolvePublicAddressesAsync(
        string host,
        int port,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(host) || port is not (80 or 443))
        {
            return [];
        }

        IReadOnlyList<IPAddress> addresses;
        if (IPAddress.TryParse(host, out var literalAddress))
        {
            addresses = [literalAddress];
        }
        else
        {
            try
            {
                addresses = await addressResolver.ResolveAsync(host, cancellationToken);
            }
            catch (Exception exception) when (exception is SocketException or ArgumentException)
            {
                return [];
            }
        }

        if (addresses.Count == 0 || addresses.Any(address => !IpAddressSafety.IsPublic(address)))
        {
            return [];
        }

        return addresses.Distinct().ToArray();
    }
}