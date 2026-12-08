using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Application.Media;

public interface IMediaMetadataExtractor
{
    Task<MediaMetadataExtractionResult> ExtractAsync(
        NormalizedMediaUrl source,
        CancellationToken cancellationToken = default);
}