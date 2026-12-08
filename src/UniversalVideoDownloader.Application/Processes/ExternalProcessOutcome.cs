namespace UniversalVideoDownloader.Application.Processes;

public enum ExternalProcessOutcome
{
    Completed,
    StartFailed,
    TimedOut,
    OutputLimitExceeded
}