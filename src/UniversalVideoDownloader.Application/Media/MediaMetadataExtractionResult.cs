using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Application.Media;

public sealed record MediaMetadataExtractionResult(
    MediaMetadata? Metadata,
    string? ErrorCode)
{
    public bool IsSuccess => Metadata is not null && ErrorCode is null;

    public static MediaMetadataExtractionResult Success(MediaMetadata metadata) =>
        new(metadata, ErrorCode: null);

    public static MediaMetadataExtractionResult Failure(string errorCode) =>
        new(Metadata: null, errorCode);
}