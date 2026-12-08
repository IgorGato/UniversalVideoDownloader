namespace UniversalVideoDownloader.Application.Processes;

public sealed record ExternalProcessResult(
    ExternalProcessOutcome Outcome,
    int? ExitCode,
    string StandardOutput,
    string StandardError,
    string? ErrorCode);