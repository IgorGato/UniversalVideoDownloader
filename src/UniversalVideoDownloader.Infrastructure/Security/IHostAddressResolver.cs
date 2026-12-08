using System.Net;

namespace UniversalVideoDownloader.Infrastructure.Security;

public interface IHostAddressResolver
{
    Task<IReadOnlyList<IPAddress>> ResolveAsync(
        string host,
        CancellationToken cancellationToken = default);
}