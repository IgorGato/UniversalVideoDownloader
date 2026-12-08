namespace UniversalVideoDownloader.Contracts.Media;

public sealed record MediaFormatResponse(
    string Id,
    string? Extension,
    string? Protocol,
    int? Width,
    int? Height,
    double? FramesPerSecond,
    string? VideoCodec,
    string? AudioCodec,
    double? TotalBitrateKbps,
    double? AudioBitrateKbps,
    long? FileSizeBytes,
    bool HasVideo,
    bool HasAudio);