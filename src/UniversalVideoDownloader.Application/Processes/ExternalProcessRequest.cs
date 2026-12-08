namespace UniversalVideoDownloader.Application.Processes;

public sealed record ExternalProcessRequest(
    string ExecutablePath,
    IReadOnlyList<string> Arguments,
    TimeSpan Timeout,
    int MaximumStandardOutputCharacters,
    int MaximumStandardErrorCharacters,
    string? WorkingDirectory = null);