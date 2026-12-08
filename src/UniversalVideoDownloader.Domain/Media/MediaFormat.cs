namespace UniversalVideoDownloader.Domain.Media;

public sealed record MediaFormat(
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