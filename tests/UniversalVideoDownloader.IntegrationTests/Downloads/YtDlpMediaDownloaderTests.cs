using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Application.Processes;
using UniversalVideoDownloader.Application.Security;
using UniversalVideoDownloader.Domain.Downloads;
using UniversalVideoDownloader.Domain.Media;
using UniversalVideoDownloader.Infrastructure.Downloads;

namespace UniversalVideoDownloader.IntegrationTests.Downloads;

public sealed class YtDlpMediaDownloaderTests : IDisposable
{
    private readonly string outputRoot = Path.Combine(
        Path.GetTempPath(),
        "UniversalVideoDownloaderTests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task DownloadAsync_WithControlledVideoOutput_ReturnsArtifactAndSafeArguments()
    {
        var runner = new StubProcessRunner(request =>
        {
            File.WriteAllBytes(Path.Combine(request.WorkingDirectory!, "media.mp4"), [1, 2, 3, 4]);
            return Completed();
        });
        var downloader = CreateDownloader(runner, maximumOutputBytes: 1024);
        var jobId = Guid.NewGuid();

        var result = await downloader.DownloadAsync(
            jobId,
            RedditSource(),
            DownloadPreset.Video);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Artifact);
        Assert.Equal("video/mp4", result.Artifact.ContentType);
        Assert.Equal(4, result.Artifact.SizeBytes);
        Assert.True(File.Exists(result.Artifact.FilePath));
        var request = Assert.Single(runner.Requests);
        Assert.Equal(Path.Combine(outputRoot, jobId.ToString("N")), request.WorkingDirectory);
        Assert.Contains("--proxy", request.Arguments);
        Assert.Contains("--max-filesize", request.Arguments);
        Assert.Contains("--remux-video", request.Arguments);
        Assert.Equal("--", request.Arguments[^2]);
        Assert.Equal(RedditSource().Uri.AbsoluteUri, request.Arguments[^1]);
    }

    [Fact]
    public async Task DownloadAsync_WhenOutputExceedsLimit_DeletesJobDirectory()
    {
        var runner = new StubProcessRunner(request =>
        {
            File.WriteAllBytes(Path.Combine(request.WorkingDirectory!, "media.mp4"), new byte[11]);
            return Completed();
        });
        var downloader = CreateDownloader(runner, maximumOutputBytes: 10);
        var jobId = Guid.NewGuid();

        var result = await downloader.DownloadAsync(jobId, RedditSource(), DownloadPreset.Video);

        Assert.Equal(DownloadErrorCodes.OutputTooLarge, result.ErrorCode);
        Assert.False(Directory.Exists(Path.Combine(outputRoot, jobId.ToString("N"))));
    }

    [Fact]
    public async Task DownloadAsync_WhenProcessFails_DeletesPartialFiles()
    {
        var runner = new StubProcessRunner(request =>
        {
            File.WriteAllBytes(Path.Combine(request.WorkingDirectory!, "media.mp4.part"), [1]);
            return new ExternalProcessResult(
                ExternalProcessOutcome.Completed,
                ExitCode: 1,
                StandardOutput: string.Empty,
                StandardError: "safe test failure",
                ErrorCode: null);
        });
        var downloader = CreateDownloader(runner, maximumOutputBytes: 1024);
        var jobId = Guid.NewGuid();

        var result = await downloader.DownloadAsync(jobId, RedditSource(), DownloadPreset.Video);

        Assert.Equal(DownloadErrorCodes.Failed, result.ErrorCode);
        Assert.False(Directory.Exists(Path.Combine(outputRoot, jobId.ToString("N"))));
    }

    [Theory]
    [InlineData(ExternalProcessOutcome.StartFailed, DownloadErrorCodes.ToolUnavailable)]
    [InlineData(ExternalProcessOutcome.TimedOut, DownloadErrorCodes.TimedOut)]
    [InlineData(ExternalProcessOutcome.OutputLimitExceeded, DownloadErrorCodes.Failed)]
    public async Task DownloadAsync_MapsSupervisedProcessOutcome(
        ExternalProcessOutcome outcome,
        string expectedErrorCode)
    {
        var runner = new StubProcessRunner(_ => new ExternalProcessResult(
            outcome,
            ExitCode: null,
            StandardOutput: string.Empty,
            StandardError: string.Empty,
            ErrorCode: "controlled_failure"));
        var downloader = CreateDownloader(runner, maximumOutputBytes: 1024);

        var result = await downloader.DownloadAsync(
            Guid.NewGuid(),
            RedditSource(),
            DownloadPreset.Video);

        Assert.Equal(expectedErrorCode, result.ErrorCode);
    }

    public void Dispose()
    {
        if (Directory.Exists(outputRoot))
        {
            Directory.Delete(outputRoot, recursive: true);
        }
    }

    private YtDlpMediaDownloader CreateDownloader(
        IExternalProcessRunner runner,
        long maximumOutputBytes) =>
        new(
            runner,
            new StubProxySessionFactory(),
            "yt-dlp.exe",
            "ffmpeg.exe",
            outputRoot,
            TimeSpan.FromMinutes(1),
            maximumOutputBytes);

    private static NormalizedMediaUrl RedditSource() =>
        new(
            new Uri("https://www.reddit.com/r/videos/comments/example"),
            MediaPlatform.Reddit);

    private static ExternalProcessResult Completed() =>
        new(
            ExternalProcessOutcome.Completed,
            ExitCode: 0,
            StandardOutput: string.Empty,
            StandardError: string.Empty,
            ErrorCode: null);

    private sealed class StubProcessRunner(
        Func<ExternalProcessRequest, ExternalProcessResult> callback) : IExternalProcessRunner
    {
        public List<ExternalProcessRequest> Requests { get; } = [];

        public Task<ExternalProcessResult> RunAsync(
            ExternalProcessRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(callback(request));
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