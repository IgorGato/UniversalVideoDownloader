namespace UniversalVideoDownloader.Application.Downloads;

public sealed record DownloadEnqueueResult(
    DownloadJobSnapshot? Job,
    string? ErrorCode)
{
    public bool IsSuccess => Job is not null && ErrorCode is null;

    public static DownloadEnqueueResult Success(DownloadJobSnapshot job) =>
        new(job, ErrorCode: null);

    public static DownloadEnqueueResult Failure(string errorCode) =>
        new(Job: null, errorCode);
}