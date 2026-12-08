using UniversalVideoDownloader.Domain.Downloads;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Application.Downloads;

public interface IMediaDownloader
{
    Task<MediaDownloadResult> DownloadAsync(
        Guid jobId,
        NormalizedMediaUrl source,
        DownloadPreset preset,
        CancellationToken cancellationToken = default);
}