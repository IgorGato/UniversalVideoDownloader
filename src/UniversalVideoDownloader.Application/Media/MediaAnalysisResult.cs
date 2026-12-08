using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Application.Media;

public sealed record MediaAnalysisResult(
    MediaMetadata? Metadata,
    string? ErrorCode)
{
    public bool IsSuccess => Metadata is not null && ErrorCode is null;

    public static MediaAnalysisResult Success(MediaMetadata metadata) =>
        new(metadata, ErrorCode: null);

    public static MediaAnalysisResult Failure(string errorCode) =>
        new(Metadata: null, errorCode);
}