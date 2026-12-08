using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Application.Media;

public sealed record MediaUrlValidationResult(
    NormalizedMediaUrl? MediaUrl,
    string? ErrorCode)
{
    public bool IsValid => MediaUrl is not null && ErrorCode is null;

    public static MediaUrlValidationResult Success(NormalizedMediaUrl mediaUrl) =>
        new(mediaUrl, ErrorCode: null);

    public static MediaUrlValidationResult Failure(string errorCode) =>
        new(MediaUrl: null, errorCode);
}