namespace UniversalVideoDownloader.Api.Configuration;

public sealed class ExternalToolOptions
{
    public const string SectionName = "ExternalTools";

    public string YtDlpPath { get; init; } = string.Empty;

    public string FfmpegPath { get; init; } = string.Empty;

    public string FfprobePath { get; init; } = string.Empty;

    public int ProbeTimeoutSeconds { get; init; } = 10;

    public int MetadataTimeoutSeconds { get; init; } = 45;
}