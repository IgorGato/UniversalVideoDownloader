namespace UniversalVideoDownloader.Application.Media;

public interface IMediaAnalysisService
{
    Task<MediaAnalysisResult> AnalyzeAsync(
        string? url,
        CancellationToken cancellationToken = default);
}