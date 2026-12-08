namespace UniversalVideoDownloader.Contracts.Downloads;

public sealed record DownloadJobResponse(
    Guid Id,
    string Preset,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version,
    string? FailureCode,
    string StatusUrl,
    string? ResultUrl);