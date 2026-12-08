using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Domain.Downloads;

public sealed class DownloadJob
{
    private DownloadJob(
        Guid id,
        NormalizedMediaUrl source,
        DownloadPreset preset,
        DateTimeOffset createdAt)
    {
        Id = id;
        Source = source;
        Preset = preset;
        Status = DownloadJobStatus.Queued;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; }

    public NormalizedMediaUrl Source { get; }

    public DownloadPreset Preset { get; }

    public DownloadJobStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    public string? FailureCode { get; private set; }

    public Guid? OutputArtifactId { get; private set; }

    public bool IsTerminal => Status is DownloadJobStatus.Completed or
        DownloadJobStatus.Failed or
        DownloadJobStatus.Cancelled;

    public static DownloadJob Create(
        NormalizedMediaUrl source,
        DownloadPreset preset,
        DateTimeOffset createdAt,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var jobId = id ?? Guid.NewGuid();
        if (jobId == Guid.Empty)
        {
            throw new ArgumentException("A download job ID cannot be empty.", nameof(id));
        }

        return new DownloadJob(jobId, source, preset, createdAt);
    }

    public void StartAnalysis(DateTimeOffset occurredAt) =>
        TransitionTo(DownloadJobStatus.Analyzing, occurredAt, DownloadJobStatus.Queued);

    public void StartDownload(DateTimeOffset occurredAt) =>
        TransitionTo(DownloadJobStatus.Downloading, occurredAt, DownloadJobStatus.Analyzing);

    public void StartProcessing(DateTimeOffset occurredAt) =>
        TransitionTo(DownloadJobStatus.Processing, occurredAt, DownloadJobStatus.Downloading);

    public void Complete(Guid outputArtifactId, DateTimeOffset occurredAt)
    {
        if (outputArtifactId == Guid.Empty)
        {
            throw new ArgumentException("An output artifact ID cannot be empty.", nameof(outputArtifactId));
        }

        TransitionTo(
            DownloadJobStatus.Completed,
            occurredAt,
            DownloadJobStatus.Downloading,
            DownloadJobStatus.Processing);
        OutputArtifactId = outputArtifactId;
    }

    public void Fail(string failureCode, DateTimeOffset occurredAt)
    {
        ValidateFailureCode(failureCode);
        TransitionTo(
            DownloadJobStatus.Failed,
            occurredAt,
            DownloadJobStatus.Queued,
            DownloadJobStatus.Analyzing,
            DownloadJobStatus.Downloading,
            DownloadJobStatus.Processing);
        FailureCode = failureCode;
    }

    public void Cancel(DateTimeOffset occurredAt) =>
        TransitionTo(
            DownloadJobStatus.Cancelled,
            occurredAt,
            DownloadJobStatus.Queued,
            DownloadJobStatus.Analyzing,
            DownloadJobStatus.Downloading,
            DownloadJobStatus.Processing);

    private void TransitionTo(
        DownloadJobStatus target,
        DateTimeOffset occurredAt,
        params DownloadJobStatus[] allowedCurrentStatuses)
    {
        if (!allowedCurrentStatuses.Contains(Status))
        {
            throw new InvalidDownloadJobTransitionException(Status, target);
        }

        if (occurredAt < UpdatedAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(occurredAt),
                "A transition timestamp cannot precede the previous update.");
        }

        Status = target;
        UpdatedAt = occurredAt;
        Version++;
    }

    private static void ValidateFailureCode(string failureCode)
    {
        if (string.IsNullOrWhiteSpace(failureCode) ||
            failureCode.Length > 128 ||
            failureCode.Any(character =>
                !char.IsAsciiLetterLower(character) &&
                !char.IsAsciiDigit(character) &&
                character != '_'))
        {
            throw new ArgumentException(
                "A failure code must contain only lowercase ASCII letters, digits, or underscores.",
                nameof(failureCode));
        }
    }
}