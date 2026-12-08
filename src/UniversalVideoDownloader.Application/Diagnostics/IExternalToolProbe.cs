namespace UniversalVideoDownloader.Application.Diagnostics;

public interface IExternalToolProbe
{
    Task<ExternalToolStatus> ProbeAsync(
        ExternalToolProbeRequest request,
        CancellationToken cancellationToken = default);
}