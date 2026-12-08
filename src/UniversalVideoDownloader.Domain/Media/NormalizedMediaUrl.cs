namespace UniversalVideoDownloader.Domain.Media;

public sealed record NormalizedMediaUrl(Uri Uri, MediaPlatform Platform)
{
    public override string ToString() => Uri.AbsoluteUri;
}