using System.Globalization;
using System.Text.Json;

using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Application.Processes;
using UniversalVideoDownloader.Application.Security;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Infrastructure.Media;

public sealed class YtDlpMetadataExtractor(
    IExternalProcessRunner processRunner,
    IOutboundProxySessionFactory proxySessionFactory,
    string executablePath,
    TimeSpan timeout) : IMediaMetadataExtractor
{
    private const int MaximumStandardOutputCharacters = 8 * 1024 * 1024;
    private const int MaximumStandardErrorCharacters = 64 * 1024;
    private const int MaximumFormats = 500;

    public async Task<MediaMetadataExtractionResult> ExtractAsync(
        NormalizedMediaUrl source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        await using var proxySession = await proxySessionFactory.StartAsync(cancellationToken);

        var processRequest = new ExternalProcessRequest(
            executablePath,
            BuildArguments(source, proxySession.ProxyUri),
            timeout,
            MaximumStandardOutputCharacters,
            MaximumStandardErrorCharacters);
        var processResult = await processRunner.RunAsync(processRequest, cancellationToken);

        if (processResult.Outcome == ExternalProcessOutcome.StartFailed)
        {
            return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.ToolUnavailable);
        }

        if (processResult.Outcome == ExternalProcessOutcome.TimedOut)
        {
            return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.TimedOut);
        }

        if (processResult.Outcome == ExternalProcessOutcome.OutputLimitExceeded)
        {
            return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.OutputTooLarge);
        }

        if (processResult.ExitCode != 0)
        {
            return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.ExtractorFailed);
        }

        return ParseMetadata(source, processResult.StandardOutput);
    }

    private static IReadOnlyList<string> BuildArguments(NormalizedMediaUrl source, Uri proxyUri) =>
    [
        "--ignore-config",
        "--no-playlist",
        "--skip-download",
        "--dump-single-json",
        "--no-warnings",
        "--no-progress",
        "--proxy",
        proxyUri.AbsoluteUri,
        "--socket-timeout",
        "10",
        "--extractor-retries",
        "1",
        "--retries",
        "1",
        "--ies",
        GetAllowedExtractors(source.Platform),
        "--",
        source.Uri.AbsoluteUri
    ];

    private static string GetAllowedExtractors(MediaPlatform platform) => platform switch
    {
        MediaPlatform.Instagram => "Instagram,InstagramIOS",
        MediaPlatform.Twitter => "twitter,twitter:shortener,twitter:card,twitter:amplify",
        MediaPlatform.TikTok => "TikTok",
        MediaPlatform.Reddit => "Reddit",
        MediaPlatform.Wikimedia => "Generic",
        _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, "Unsupported media platform.")
    };

    private static MediaMetadataExtractionResult ParseMetadata(
        NormalizedMediaUrl source,
        string json)
    {
        try
        {
            using var document = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                    MaxDepth = 64
                });
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.InvalidOutput);
            }

            if (IsCollection(root))
            {
                return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.CollectionNotSupported);
            }

            var id = GetRequiredString(root, "id", maximumLength: 256);
            var title = GetRequiredString(root, "title", maximumLength: 512);
            var extractor = GetOptionalString(root, "extractor_key", maximumLength: 128) ??
                            GetOptionalString(root, "extractor", maximumLength: 128);

            if (id is null || title is null || extractor is null)
            {
                return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.InvalidOutput);
            }

            var metadata = new MediaMetadata(
                id,
                source,
                extractor,
                title,
                GetOptionalString(root, "description", maximumLength: 4096),
                GetNullableDouble(root, "duration"),
                GetHttpUri(root, "thumbnail"),
                ParseFormats(root));

            return MediaMetadataExtractionResult.Success(metadata);
        }
        catch (JsonException)
        {
            return MediaMetadataExtractionResult.Failure(MediaExtractionErrorCodes.InvalidOutput);
        }
    }

    private static bool IsCollection(JsonElement root)
    {
        var type = GetOptionalString(root, "_type", maximumLength: 32);
        return type is "playlist" or "multi_video" || root.TryGetProperty("entries", out _);
    }

    private static IReadOnlyList<MediaFormat> ParseFormats(JsonElement root)
    {
        if (!root.TryGetProperty("formats", out var formatsElement) ||
            formatsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var formats = new List<MediaFormat>();
        foreach (var element in formatsElement.EnumerateArray().Take(MaximumFormats))
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var formatId = GetRequiredString(element, "format_id", maximumLength: 128);
            if (formatId is null)
            {
                continue;
            }

            var videoCodec = NormalizeCodec(GetOptionalString(element, "vcodec", maximumLength: 128));
            var audioCodec = NormalizeCodec(GetOptionalString(element, "acodec", maximumLength: 128));

            formats.Add(new MediaFormat(
                formatId,
                GetOptionalString(element, "ext", maximumLength: 16),
                GetOptionalString(element, "protocol", maximumLength: 32),
                GetNullableInt32(element, "width"),
                GetNullableInt32(element, "height"),
                GetNullableDouble(element, "fps"),
                videoCodec,
                audioCodec,
                GetNullableDouble(element, "tbr"),
                GetNullableDouble(element, "abr"),
                GetNullableInt64(element, "filesize") ?? GetNullableInt64(element, "filesize_approx"),
                HasVideo: videoCodec is not null,
                HasAudio: audioCodec is not null));
        }

        return formats;
    }

    private static string? GetRequiredString(JsonElement element, string propertyName, int maximumLength)
    {
        var value = GetOptionalString(element, propertyName, maximumLength);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? GetOptionalString(JsonElement element, string propertyName, int maximumLength)
    {
        if (!element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var value = property.GetString()?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length <= maximumLength ? value : value[..maximumLength];
    }

    private static double? GetNullableDouble(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        if (property.ValueKind == JsonValueKind.Number && property.TryGetDouble(out var number))
        {
            return double.IsFinite(number) && number >= 0 ? number : null;
        }

        if (property.ValueKind == JsonValueKind.String &&
            double.TryParse(property.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            return double.IsFinite(number) && number >= 0 ? number : null;
        }

        return null;
    }

    private static int? GetNullableInt32(JsonElement element, string propertyName)
    {
        var number = GetNullableDouble(element, propertyName);
        return number is >= 0 and <= int.MaxValue ? Convert.ToInt32(Math.Truncate(number.Value)) : null;
    }

    private static long? GetNullableInt64(JsonElement element, string propertyName)
    {
        var number = GetNullableDouble(element, propertyName);
        return number is >= 0 and <= long.MaxValue ? Convert.ToInt64(Math.Truncate(number.Value)) : null;
    }

    private static Uri? GetHttpUri(JsonElement element, string propertyName)
    {
        var value = GetOptionalString(element, propertyName, maximumLength: 4096);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        return uri;
    }

    private static string? NormalizeCodec(string? codec) =>
        codec is null || codec.Equals("none", StringComparison.OrdinalIgnoreCase) ? null : codec;
}