using UniversalVideoDownloader.Domain.Downloads;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.UnitTests.Downloads;

public sealed class DownloadJobTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly NormalizedMediaUrl Source = new(
        new Uri("https://www.reddit.com/r/videos/comments/example"),
        MediaPlatform.Reddit);

    [Fact]
    public void Create_InitializesQueuedJob()
    {
        var id = Guid.NewGuid();

        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt, id);

        Assert.Equal(id, job.Id);
        Assert.Equal(DownloadJobStatus.Queued, job.Status);
        Assert.Equal(DownloadPreset.Video, job.Preset);
        Assert.Equal(CreatedAt, job.CreatedAt);
        Assert.Equal(CreatedAt, job.UpdatedAt);
        Assert.Equal(0, job.Version);
        Assert.False(job.IsTerminal);
    }

    [Fact]
    public void ProcessingFlow_TransitionsToCompleted()
    {
        var job = DownloadJob.Create(Source, DownloadPreset.AudioMp3, CreatedAt);
        var artifactId = Guid.NewGuid();

        job.StartAnalysis(CreatedAt.AddMinutes(1));
        job.StartDownload(CreatedAt.AddMinutes(2));
        job.StartProcessing(CreatedAt.AddMinutes(3));
        job.Complete(artifactId, CreatedAt.AddMinutes(4));

        Assert.Equal(DownloadJobStatus.Completed, job.Status);
        Assert.Equal(artifactId, job.OutputArtifactId);
        Assert.Equal(4, job.Version);
        Assert.True(job.IsTerminal);
    }

    [Fact]
    public void DownloadWithoutProcessing_CanComplete()
    {
        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt);
        job.StartAnalysis(CreatedAt);
        job.StartDownload(CreatedAt);

        job.Complete(Guid.NewGuid(), CreatedAt);

        Assert.Equal(DownloadJobStatus.Completed, job.Status);
    }

    [Theory]
    [InlineData(DownloadJobStatus.Queued)]
    [InlineData(DownloadJobStatus.Analyzing)]
    [InlineData(DownloadJobStatus.Downloading)]
    [InlineData(DownloadJobStatus.Processing)]
    public void Cancel_FromNonterminalStatus_TransitionsToCancelled(DownloadJobStatus status)
    {
        var job = CreateAtStatus(status);

        job.Cancel(CreatedAt.AddHours(1));

        Assert.Equal(DownloadJobStatus.Cancelled, job.Status);
        Assert.True(job.IsTerminal);
    }

    [Fact]
    public void Fail_StoresOnlyStableFailureCode()
    {
        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt);

        job.Fail("download_timeout", CreatedAt.AddMinutes(1));

        Assert.Equal(DownloadJobStatus.Failed, job.Status);
        Assert.Equal("download_timeout", job.FailureCode);
        Assert.True(job.IsTerminal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Contains spaces")]
    [InlineData("UPPERCASE")]
    [InlineData("path/traversal")]
    public void Fail_WithUnsafeFailureCode_Throws(string failureCode)
    {
        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt);

        Assert.Throws<ArgumentException>(() => job.Fail(failureCode, CreatedAt));
    }

    [Fact]
    public void Transition_FromTerminalStatus_Throws()
    {
        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt);
        job.Cancel(CreatedAt);

        var exception = Assert.Throws<InvalidDownloadJobTransitionException>(
            () => job.StartAnalysis(CreatedAt));

        Assert.Equal(DownloadJobStatus.Cancelled, exception.CurrentStatus);
        Assert.Equal(DownloadJobStatus.Analyzing, exception.RequestedStatus);
    }

    [Fact]
    public void Transition_WithEarlierTimestamp_Throws()
    {
        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => job.StartAnalysis(CreatedAt.AddTicks(-1)));
    }

    private static DownloadJob CreateAtStatus(DownloadJobStatus status)
    {
        var job = DownloadJob.Create(Source, DownloadPreset.Video, CreatedAt);
        if (status is DownloadJobStatus.Analyzing or
            DownloadJobStatus.Downloading or
            DownloadJobStatus.Processing)
        {
            job.StartAnalysis(CreatedAt);
        }

        if (status is DownloadJobStatus.Downloading or DownloadJobStatus.Processing)
        {
            job.StartDownload(CreatedAt);
        }

        if (status is DownloadJobStatus.Processing)
        {
            job.StartProcessing(CreatedAt);
        }

        return job;
    }
}