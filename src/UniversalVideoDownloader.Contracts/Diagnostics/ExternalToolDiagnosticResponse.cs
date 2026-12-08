namespace UniversalVideoDownloader.Contracts.Diagnostics;

public sealed record ExternalToolDiagnosticResponse(
    string Name,
    string Status,
    string? Version,
    string? ErrorCode);