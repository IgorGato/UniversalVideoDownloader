using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Application.Processes;
using UniversalVideoDownloader.Application.Security;
using UniversalVideoDownloader.Domain.Media;
using UniversalVideoDownloader.Infrastructure.Media;

namespace UniversalVideoDownloader.IntegrationTests.Media;

public sealed class YtDlpMetadataExtractorTests
{
    private static readonly NormalizedMediaUrl Source = new(
        new Uri("https://x.com/user/status/123?value=--dangerous"),
        MediaPlatform.Twitter);

    [Fact]
    public async Task ExtractAsync_ParsesNormalizedMetadataAndFormats()
    {
        const string json = """
            {
              "id": "123",
              "title": "Example title",
              "description": "Example description",
              "extractor_key": "Twitter",
              "duration": 12.5,
              "thumbnail": "https://cdn.example.test/thumb.jpg",
              "formats": [
                {
                  "format_id": "h264-720",
                  "ext": "mp4",
                  "protocol": "https",
                  "width": 1280,
                  "height": 720,
                  "fps": 30,
                  "vcodec": "avc1.64001f",
                  "acodec": "mp4a.40.2",
                  "tbr": 1500.5,
                  "abr": 128,
                  "filesize_approx": 1000000
                },
                {
                  "format_id": "audio",
                  "ext": "m4a",
                  "vcodec": "none",
                  "acodec": "mp4a.40.2"
                }
              ]
            }
            """;
        var runner = new StubProcessRunner(Completed(json));
        var extractor = new YtDlpMetadataExtractor(
            runner,
            new StubProxySessionFactory(),
            "yt-dlp.exe",
            TimeSpan.FromSeconds(30));

        var result = await extractor.ExtractAsync(Source, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("123", result.Metadata?.Id);
        Assert.Equal("Example title", result.Metadata?.Title);
        Assert.Equal("Twitter", result.Metadata?.Extractor);
        Assert.Equal(12.5, result.Metadata?.DurationSeconds);
        Assert.Equal(2, result.Metadata?.Formats.Count);
        Assert.True(result.Metadata?.Formats[0].HasVideo);
        Assert.True(result.Metadata?.Formats[0].HasAudio);
        Assert.False(result.Metadata?.Formats[1].HasVideo);
        Assert.True(result.Metadata?.Formats[1].HasAudio);

        var arguments = Assert.Single(runner.Requests).Arguments;
        Assert.Equal("--", arguments[^2]);
        Assert.Equal(Source.Uri.AbsoluteUri, arguments[^1]);
        Assert.Contains("twitter,twitter:shortener,twitter:card,twitter:amplify", arguments);
        var proxyIndex = arguments.ToList().IndexOf("--proxy");
        Assert.True(proxyIndex >= 0);
        Assert.Equal("http://uvd:token@127.0.0.1:49152/", arguments[proxyIndex + 1]);
    }

    [Theory]
    [InlineData("not-json", MediaExtractionErrorCodes.InvalidOutput)]
    [InlineData("{}", MediaExtractionErrorCodes.InvalidOutput)]
    [InlineData("{\"_type\":\"playlist\",\"entries\":[]}", MediaExtractionErrorCodes.CollectionNotSupported)]
    public async Task ExtractAsync_RejectsInvalidOrCollectionOutput(string output, string expectedError)
    {
        var extractor = new YtDlpMetadataExtractor(
            new StubProcessRunner(Completed(output)),
            new StubProxySessionFactory(),
            "yt-dlp.exe",
            TimeSpan.FromSeconds(30));

        var result = await extractor.ExtractAsync(Source, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedError, result.ErrorCode);
    }

    [Theory]
    [InlineData(ExternalProcessOutcome.StartFailed, null, MediaExtractionErrorCodes.ToolUnavailable)]
    [InlineData(ExternalProcessOutcome.TimedOut, null, MediaExtractionErrorCodes.TimedOut)]
    [InlineData(ExternalProcessOutcome.OutputLimitExceeded, null, MediaExtractionErrorCodes.OutputTooLarge)]
    [InlineData(ExternalProcessOutcome.Completed, 1, MediaExtractionErrorCodes.ExtractorFailed)]
    public async Task ExtractAsync_MapsProcessFailures(
        ExternalProcessOutcome outcome,
        int? exitCode,
        string expectedError)
    {
        var processResult = new ExternalProcessResult(outcome, exitCode, string.Empty, string.Empty, "failure");
        var extractor = new YtDlpMetadataExtractor(
            new StubProcessRunner(processResult),
            new StubProxySessionFactory(),
            "yt-dlp.exe",
            TimeSpan.FromSeconds(30));

        var result = await extractor.ExtractAsync(Source, CancellationToken.None);

        Assert.Equal(expectedError, result.ErrorCode);
    }

    private static ExternalProcessResult Completed(string output) =>
        new(
            ExternalProcessOutcome.Completed,
            ExitCode: 0,
            StandardOutput: output,
            StandardError: string.Empty,
            ErrorCode: null);

    private sealed class StubProcessRunner(ExternalProcessResult result) : IExternalProcessRunner
    {
        public List<ExternalProcessRequest> Requests { get; } = [];

        public Task<ExternalProcessResult> RunAsync(
            ExternalProcessRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(result);
        }
    }

    private sealed class StubProxySessionFactory : IOutboundProxySessionFactory
    {
        public ValueTask<IOutboundProxySession> StartAsync(
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IOutboundProxySession>(new StubProxySession());
    }

    private sealed class StubProxySession : IOutboundProxySession
    {
        public Uri ProxyUri { get; } = new("http://uvd:token@127.0.0.1:49152/");

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}