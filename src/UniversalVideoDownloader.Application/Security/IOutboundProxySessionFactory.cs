namespace UniversalVideoDownloader.Application.Security;

public interface IOutboundProxySessionFactory
{
    ValueTask<IOutboundProxySession> StartAsync(
        CancellationToken cancellationToken = default);
}