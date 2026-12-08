namespace UniversalVideoDownloader.Application.Security;

public interface IOutboundProxySession : IAsyncDisposable
{
    Uri ProxyUri { get; }
}