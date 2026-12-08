namespace UniversalVideoDownloader.Application.Downloads;

public sealed record MediaDownloadResult(
    DownloadArtifact? Artifact,
    string? ErrorCode)
{
    public bool IsSuccess => Artifact is not null && ErrorCode is null;

    public static MediaDownloadResult Success(DownloadArtifact artifact) =>
        new(artifact, ErrorCode: null);

    public static MediaDownloadResult Failure(string errorCode) =>
        new(Artifact: null, errorCode);
}