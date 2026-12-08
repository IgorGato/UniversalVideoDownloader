namespace UniversalVideoDownloader.Application.Downloads;

public sealed record DownloadArtifact(
    Guid Id,
    string FilePath,
    string ContentType,
    string DownloadFileName,
    long SizeBytes);