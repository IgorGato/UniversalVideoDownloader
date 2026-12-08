namespace UniversalVideoDownloader.Domain.Downloads;

public enum DownloadJobStatus
{
    Queued,
    Analyzing,
    Downloading,
    Processing,
    Completed,
    Failed,
    Cancelled
}