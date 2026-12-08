namespace UniversalVideoDownloader.Api.Configuration;

public sealed class DownloadOptions
{
    public const string SectionName = "Downloads";

    public string OutputPath { get; init; } = "../../data/downloads";

    public int QueueCapacity { get; init; } = 20;

    public int ConcurrentJobs { get; init; } = 2;

    public int TimeoutMinutes { get; init; } = 90;

    public long MaximumOutputBytes { get; init; } = 2L * 1024 * 1024 * 1024;
}