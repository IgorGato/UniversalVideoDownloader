using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Domain.Downloads;
using UniversalVideoDownloader.Domain.Media;
using UniversalVideoDownloader.Infrastructure.Downloads;

namespace UniversalVideoDownloader.IntegrationTests.Downloads;

public sealed class InMemoryDownloadJobCoordinatorTests
{
    private static readonly NormalizedMediaUrl Source = new(
        new Uri("https://www.reddit.com/r/videos/comments/example"),
        MediaPlatform.Reddit);

    [Fact]
    public async Task ProcessNextAsync_CompletesQueuedDownload()
    {
        var artifact = new DownloadArtifact(
            Guid.NewGuid(),
            "controlled-test.mp4",
            "video/mp4",
            "test.mp4",
            4);
        using var coordinator = CreateCoordinator(
            new StubDownloader(MediaDownloadResult.Success(artifact)));
        var enqueue = await coordinator.EnqueueAsync(Source.Uri.AbsoluteUri, DownloadPreset.Video);

        await coordinator.ProcessNextAsync();

        var job = coordinator.GetJob(enqueue.Job!.Id);
        Assert.Equal(DownloadJobStatus.Completed, job?.Status);
        Assert.Equal(artifact, coordinator.GetArtifact(enqueue.Job.Id));
    }

    [Fact]
    public async Task Cancel_QueuedJobPreventsDownload()
    {
        var downloader = new StubDownloader(MediaDownloadResult.Failure(DownloadErrorCodes.Failed));
        using var coordinator = CreateCoordinator(downloader);
        var enqueue = await coordinator.EnqueueAsync(Source.Uri.AbsoluteUri, DownloadPreset.Video);

        var cancelled = coordinator.Cancel(enqueue.Job!.Id);
        await coordinator.ProcessNextAsync();

        Assert.True(cancelled);
        Assert.Equal(DownloadJobStatus.Cancelled, coordinator.GetJob(enqueue.Job.Id)?.Status);
        Assert.Equal(0, downloader.CallCount);
    }

    [Fact]
    public async Task Cancel_RunningJobCancelsDownloaderAndTransitionsJob()
    {
        var downloader = new BlockingDownloader();
        using var coordinator = CreateCoordinator(downloader);
        var enqueue = await coordinator.EnqueueAsync(Source.Uri.AbsoluteUri, DownloadPreset.Video);
        var processing = coordinator.ProcessNextAsync();
        await downloader.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var cancelled = coordinator.Cancel(enqueue.Job!.Id);
        await processing.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(cancelled);
        Assert.True(downloader.ObservedCancellation);
        Assert.Equal(DownloadJobStatus.Cancelled, coordinator.GetJob(enqueue.Job.Id)?.Status);
    }

    [Fact]
    public async Task EnqueueAsync_WhenQueueIsFull_ReturnsStableError()
    {
        using var coordinator = CreateCoordinator(
            new StubDownloader(MediaDownloadResult.Failure(DownloadErrorCodes.Failed)),
            queueCapacity: 1);

        var first = await coordinator.EnqueueAsync(Source.Uri.AbsoluteUri, DownloadPreset.Video);
        var second = await coordinator.EnqueueAsync(Source.Uri.AbsoluteUri, DownloadPreset.Video);

        Assert.True(first.IsSuccess);
        Assert.Equal(DownloadErrorCodes.QueueFull, second.ErrorCode);
    }

    private static InMemoryDownloadJobCoordinator CreateCoordinator(
        IMediaDownloader downloader,
        int queueCapacity = 20) =>
        new(
            new StubUrlValidator(),
            downloader,
            TimeProvider.System,
            queueCapacity);

    private sealed class StubUrlValidator : IMediaUrlValidator
    {
        public Task<MediaUrlValidationResult> ValidateAsync(
            string? input,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(MediaUrlValidationResult.Success(Source));
    }

    private sealed class StubDownloader(MediaDownloadResult result) : IMediaDownloader
    {
        public int CallCount { get; private set; }

        public Task<MediaDownloadResult> DownloadAsync(
            Guid jobId,
            NormalizedMediaUrl source,
            DownloadPreset preset,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(result);
        }
    }

    private sealed class BlockingDownloader : IMediaDownloader
    {
        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public bool ObservedCancellation { get; private set; }

        public async Task<MediaDownloadResult> DownloadAsync(
            Guid jobId,
            NormalizedMediaUrl source,
            DownloadPreset preset,
            CancellationToken cancellationToken = default)
        {
            Started.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new InvalidOperationException("The controlled download should have been cancelled.");
            }
            catch (OperationCanceledException)
            {
                ObservedCancellation = true;
                throw;
            }
        }
    }
}