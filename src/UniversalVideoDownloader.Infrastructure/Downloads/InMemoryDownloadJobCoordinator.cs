using System.Collections.Concurrent;
using System.Threading.Channels;

using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Domain.Downloads;

namespace UniversalVideoDownloader.Infrastructure.Downloads;

public sealed class InMemoryDownloadJobCoordinator : IDownloadJobCoordinator, IDisposable
{
    private readonly IMediaUrlValidator urlValidator;
    private readonly IMediaDownloader mediaDownloader;
    private readonly TimeProvider timeProvider;
    private readonly Channel<Guid> queue;
    private readonly ConcurrentDictionary<Guid, JobEntry> jobs = new();
    private int disposed;

    public InMemoryDownloadJobCoordinator(
        IMediaUrlValidator urlValidator,
        IMediaDownloader mediaDownloader,
        TimeProvider timeProvider,
        int queueCapacity = 20)
    {
        if (queueCapacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(queueCapacity));
        }

        this.urlValidator = urlValidator;
        this.mediaDownloader = mediaDownloader;
        this.timeProvider = timeProvider;
        queue = Channel.CreateBounded<Guid>(new BoundedChannelOptions(queueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
    }

    public async Task<DownloadEnqueueResult> EnqueueAsync(
        string? url,
        DownloadPreset preset,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        var validation = await urlValidator.ValidateAsync(url, cancellationToken);
        if (!validation.IsValid)
        {
            return DownloadEnqueueResult.Failure(validation.ErrorCode!);
        }

        var job = DownloadJob.Create(validation.MediaUrl!, preset, timeProvider.GetUtcNow());
        var entry = new JobEntry(job);
        if (!jobs.TryAdd(job.Id, entry))
        {
            throw new InvalidOperationException("A generated download job ID already exists.");
        }

        if (!queue.Writer.TryWrite(job.Id))
        {
            jobs.TryRemove(job.Id, out _);
            entry.Dispose();
            return DownloadEnqueueResult.Failure(DownloadErrorCodes.QueueFull);
        }

        return DownloadEnqueueResult.Success(ToSnapshot(job));
    }

    public DownloadJobSnapshot? GetJob(Guid jobId)
    {
        if (!jobs.TryGetValue(jobId, out var entry))
        {
            return null;
        }

        lock (entry.SyncRoot)
        {
            return ToSnapshot(entry.Job);
        }
    }

    public DownloadArtifact? GetArtifact(Guid jobId)
    {
        if (!jobs.TryGetValue(jobId, out var entry))
        {
            return null;
        }

        lock (entry.SyncRoot)
        {
            return entry.Job.Status == DownloadJobStatus.Completed ? entry.Artifact : null;
        }
    }

    public bool Cancel(Guid jobId)
    {
        if (!jobs.TryGetValue(jobId, out var entry))
        {
            return false;
        }

        lock (entry.SyncRoot)
        {
            if (entry.Job.IsTerminal)
            {
                return false;
            }

            entry.Job.Cancel(timeProvider.GetUtcNow());
            entry.Cancellation.Cancel();
            return true;
        }
    }

    public async Task ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        var jobId = await queue.Reader.ReadAsync(cancellationToken);
        if (!jobs.TryGetValue(jobId, out var entry))
        {
            return;
        }

        lock (entry.SyncRoot)
        {
            if (entry.Job.IsTerminal)
            {
                return;
            }

            var now = timeProvider.GetUtcNow();
            entry.Job.StartAnalysis(now);
            entry.Job.StartDownload(now);
        }

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            entry.Cancellation.Token);
        try
        {
            var result = await mediaDownloader.DownloadAsync(
                entry.Job.Id,
                entry.Job.Source,
                entry.Job.Preset,
                linkedCancellation.Token);

            lock (entry.SyncRoot)
            {
                if (entry.Job.IsTerminal)
                {
                    return;
                }

                var now = timeProvider.GetUtcNow();
                if (result.IsSuccess)
                {
                    entry.Job.StartProcessing(now);
                    entry.Artifact = result.Artifact;
                    entry.Job.Complete(result.Artifact!.Id, now);
                }
                else
                {
                    entry.Job.Fail(result.ErrorCode!, now);
                }
            }
        }
        catch (OperationCanceledException) when (linkedCancellation.IsCancellationRequested)
        {
            lock (entry.SyncRoot)
            {
                if (!entry.Job.IsTerminal)
                {
                    entry.Job.Cancel(timeProvider.GetUtcNow());
                }
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        queue.Writer.TryComplete();
        foreach (var entry in jobs.Values)
        {
            entry.Dispose();
        }
    }

    private static DownloadJobSnapshot ToSnapshot(DownloadJob job) =>
        new(
            job.Id,
            job.Preset,
            job.Status,
            job.CreatedAt,
            job.UpdatedAt,
            job.Version,
            job.FailureCode,
            job.OutputArtifactId);

    private sealed class JobEntry(DownloadJob job) : IDisposable
    {
        public object SyncRoot { get; } = new();

        public DownloadJob Job { get; } = job;

        public CancellationTokenSource Cancellation { get; } = new();

        public DownloadArtifact? Artifact { get; set; }

        public void Dispose() => Cancellation.Dispose();
    }
}