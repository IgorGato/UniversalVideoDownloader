namespace UniversalVideoDownloader.Application.Media;

public static class MediaExtractionErrorCodes
{
    public const string ToolUnavailable = "yt_dlp_unavailable";
    public const string TimedOut = "extraction_timeout";
    public const string ExtractorFailed = "extractor_failed";
    public const string OutputTooLarge = "extractor_output_too_large";
    public const string InvalidOutput = "invalid_extractor_output";
    public const string CollectionNotSupported = "collection_not_supported";
}