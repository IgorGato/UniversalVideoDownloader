namespace UniversalVideoDownloader.Application.Diagnostics;

public sealed record ExternalToolStatus(
    string Name,
    ExternalToolAvailability Availability,
    string? Version,
    string? ErrorCode);