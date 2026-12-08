using UniversalVideoDownloader.Domain.Downloads;

namespace UniversalVideoDownloader.Application.Downloads;

public sealed record DownloadJobSnapshot(
    Guid Id,
    DownloadPreset Preset,
    DownloadJobStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    string? FailureCode,
    Guid? OutputArtifactId);