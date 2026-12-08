namespace UniversalVideoDownloader.Application.Downloads;

public static class DownloadErrorCodes
{
    public const string QueueFull = "download_queue_full";
    public const string ToolUnavailable = "download_tool_unavailable";
    public const string TimedOut = "download_timeout";
    public const string Failed = "download_failed";
    public const string OutputTooLarge = "download_output_too_large";
    public const string InvalidOutput = "download_invalid_output";
}