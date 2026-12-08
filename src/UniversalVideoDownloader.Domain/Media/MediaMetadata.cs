namespace UniversalVideoDownloader.Domain.Media;

public sealed record MediaMetadata(
    string Id,
    NormalizedMediaUrl Source,
    string Extractor,
    string Title,
    string? Description,
    double? DurationSeconds,
    Uri? ThumbnailUrl,
    IReadOnlyList<MediaFormat> Formats);