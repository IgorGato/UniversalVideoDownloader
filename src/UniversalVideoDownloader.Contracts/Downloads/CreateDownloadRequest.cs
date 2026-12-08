namespace UniversalVideoDownloader.Contracts.Downloads;

public sealed record CreateDownloadRequest(string? Url, string? Preset);