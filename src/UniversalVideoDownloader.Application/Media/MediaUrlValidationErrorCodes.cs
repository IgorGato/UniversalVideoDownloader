namespace UniversalVideoDownloader.Application.Media;

public static class MediaUrlValidationErrorCodes
{
    public const string InvalidUrl = "invalid_url";
    public const string UnsupportedScheme = "unsupported_scheme";
    public const string EmbeddedCredentials = "embedded_credentials_not_allowed";
    public const string UnsupportedPort = "unsupported_port";
    public const string UnsupportedPlatform = "unsupported_platform";
    public const string DnsResolutionFailed = "dns_resolution_failed";
    public const string UnsafeDestination = "unsafe_destination";
}