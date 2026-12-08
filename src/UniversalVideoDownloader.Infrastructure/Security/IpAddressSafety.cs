using System.Net;
using System.Net.Sockets;

namespace UniversalVideoDownloader.Infrastructure.Security;

internal static class IpAddressSafety
{
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsPublicIpv4(address.GetAddressBytes()),
            AddressFamily.InterNetworkV6 => IsPublicIpv6(address),
            _ => false
        };
    }

    private static bool IsPublicIpv4(byte[] bytes)
    {
        var first = bytes[0];
        var second = bytes[1];
        var third = bytes[2];

        return first != 0 &&
               first != 10 &&
               first != 127 &&
               !(first == 100 && second is >= 64 and <= 127) &&
               !(first == 169 && second == 254) &&
               !(first == 172 && second is >= 16 and <= 31) &&
               !(first == 192 && second == 0 && third == 0) &&
               !(first == 192 && second == 0 && third == 2) &&
               !(first == 192 && second == 168) &&
               !(first == 198 && second is 18 or 19) &&
               !(first == 198 && second == 51 && third == 100) &&
               !(first == 203 && second == 0 && third == 113) &&
               first < 224;
    }

    private static bool IsPublicIpv6(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) ||
            address.Equals(IPAddress.IPv6None) ||
            address.Equals(IPAddress.IPv6Any) ||
            address.IsIPv6LinkLocal ||
            address.IsIPv6Multicast ||
            address.IsIPv6SiteLocal)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();

        var isUniqueLocal = (bytes[0] & 0xFE) == 0xFC;
        var isDocumentation = bytes[0] == 0x20 &&
                              bytes[1] == 0x01 &&
                              bytes[2] == 0x0D &&
                              bytes[3] == 0xB8;

        return !isUniqueLocal && !isDocumentation;
    }
}