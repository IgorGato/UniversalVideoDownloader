namespace UniversalVideoDownloader.Web.Services;

public sealed class ApiCallException(
    string message,
    string? errorCode,
    int statusCode) : Exception(message)
{
    public string? ErrorCode { get; } = errorCode;

    public int StatusCode { get; } = statusCode;
}