using UniversalVideoDownloader.Domain.Downloads;

namespace UniversalVideoDownloader.Application.Downloads;

public interface IDownloadJobCoordinator
{
    Task<DownloadEnqueueResult> EnqueueAsync(
        string? url,
        DownloadPreset preset,
        CancellationToken cancellationToken = default);

    DownloadJobSnapshot? GetJob(Guid jobId);

    DownloadArtifact? GetArtifact(Guid jobId);

    bool Cancel(Guid jobId);

    Task ProcessNextAsync(CancellationToken cancellationToken = default);
}