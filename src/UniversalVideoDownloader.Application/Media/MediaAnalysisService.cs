namespace UniversalVideoDownloader.Application.Media;

public sealed class MediaAnalysisService(
    IMediaUrlValidator urlValidator,
    IMediaMetadataExtractor metadataExtractor) : IMediaAnalysisService
{
    public async Task<MediaAnalysisResult> AnalyzeAsync(
        string? url,
        CancellationToken cancellationToken = default)
    {
        var validation = await urlValidator.ValidateAsync(url, cancellationToken);
        if (!validation.IsValid)
        {
            return MediaAnalysisResult.Failure(validation.ErrorCode!);
        }

        var extraction = await metadataExtractor.ExtractAsync(validation.MediaUrl!, cancellationToken);
        return extraction.IsSuccess
            ? MediaAnalysisResult.Success(extraction.Metadata!)
            : MediaAnalysisResult.Failure(extraction.ErrorCode!);
    }
}