namespace UniversalVideoDownloader.Domain.Downloads;

public sealed class InvalidDownloadJobTransitionException(
    DownloadJobStatus currentStatus,
    DownloadJobStatus requestedStatus) : InvalidOperationException(
        $"A download job cannot transition from {currentStatus} to {requestedStatus}.")
{
    public DownloadJobStatus CurrentStatus { get; } = currentStatus;

    public DownloadJobStatus RequestedStatus { get; } = requestedStatus;
}