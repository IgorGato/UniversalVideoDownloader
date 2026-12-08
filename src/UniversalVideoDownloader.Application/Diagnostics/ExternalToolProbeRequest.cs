namespace UniversalVideoDownloader.Application.Diagnostics;

public sealed record ExternalToolProbeRequest(
    string Name,
    string ExecutablePath,
    IReadOnlyList<string> VersionArguments,
    TimeSpan Timeout);