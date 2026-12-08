using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.UnitTests.Media;

public sealed class MediaAnalysisServiceTests
{
    [Fact]
    public async Task AnalyzeAsync_WhenUrlIsInvalid_DoesNotCallExtractor()
    {
        var extractor = new StubMetadataExtractor();
        var service = new MediaAnalysisService(
            new StubUrlValidator(MediaUrlValidationResult.Failure(
                MediaUrlValidationErrorCodes.InvalidUrl)),
            extractor);

        var result = await service.AnalyzeAsync("not-a-url");

        Assert.False(result.IsSuccess);
        Assert.Equal(MediaUrlValidationErrorCodes.InvalidUrl, result.ErrorCode);
        Assert.Equal(0, extractor.CallCount);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenExtractionSucceeds_ReturnsMetadata()
    {
        var source = new NormalizedMediaUrl(
            new Uri("https://www.reddit.com/r/videos/comments/example"),
            MediaPlatform.Reddit);
        var metadata = new MediaMetadata(
            "example",
            source,
            "Reddit",
            "Example",
            Description: null,
            DurationSeconds: 12,
            ThumbnailUrl: null,
            Formats: []);
        var service = new MediaAnalysisService(
            new StubUrlValidator(MediaUrlValidationResult.Success(source)),
            new StubMetadataExtractor(MediaMetadataExtractionResult.Success(metadata)));

        var result = await service.AnalyzeAsync(source.Uri.AbsoluteUri);

        Assert.True(result.IsSuccess);
        Assert.Same(metadata, result.Metadata);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenExtractionFails_PropagatesSafeErrorCode()
    {
        var source = new NormalizedMediaUrl(
            new Uri("https://www.tiktok.com/@example/video/1"),
            MediaPlatform.TikTok);
        var service = new MediaAnalysisService(
            new StubUrlValidator(MediaUrlValidationResult.Success(source)),
            new StubMetadataExtractor(MediaMetadataExtractionResult.Failure(
                MediaExtractionErrorCodes.TimedOut)));

        var result = await service.AnalyzeAsync(source.Uri.AbsoluteUri);

        Assert.False(result.IsSuccess);
        Assert.Equal(MediaExtractionErrorCodes.TimedOut, result.ErrorCode);
    }

    private sealed class StubUrlValidator(MediaUrlValidationResult result) : IMediaUrlValidator
    {
        public Task<MediaUrlValidationResult> ValidateAsync(
            string? input,
            CancellationToken cancellationToken = default) => Task.FromResult(result);
    }

    private sealed class StubMetadataExtractor(
        MediaMetadataExtractionResult? result = null) : IMediaMetadataExtractor
    {
        public int CallCount { get; private set; }

        public Task<MediaMetadataExtractionResult> ExtractAsync(
            NormalizedMediaUrl source,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(result ?? MediaMetadataExtractionResult.Failure(
                MediaExtractionErrorCodes.ExtractorFailed));
        }
    }
}