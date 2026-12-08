namespace UniversalVideoDownloader.Contracts.Media;

public sealed record MediaAnalysisResponse(
    string Id,
    string Platform,
    string Extractor,
    string Title,
    string? Description,
    double? DurationSeconds,
    string? ThumbnailUrl,
    IReadOnlyList<MediaFormatResponse> Formats);