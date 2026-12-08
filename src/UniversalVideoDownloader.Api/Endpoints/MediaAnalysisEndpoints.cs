using System.Text.Json;

using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Contracts.Media;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Api.Endpoints;

public static class MediaAnalysisEndpoints
{
    public const string RateLimiterPolicy = "metadata-analysis";

    public static IEndpointRouteBuilder MapMediaAnalysisEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
                "/api/v1/media/analyze",
                async (
                    HttpRequest httpRequest,
                    IMediaAnalysisService analysisService,
                    CancellationToken cancellationToken) =>
                {
                    AnalyzeMediaRequest? request;
                    try
                    {
                        request = await httpRequest.ReadFromJsonAsync<AnalyzeMediaRequest>(
                            cancellationToken);
                    }
                    catch (JsonException)
                    {
                        return CreateProblem("invalid_request");
                    }

                    if (request is null)
                    {
                        return CreateProblem("invalid_request");
                    }

                    var result = await analysisService.AnalyzeAsync(request.Url, cancellationToken);
                    if (!result.IsSuccess)
                    {
                        return CreateProblem(result.ErrorCode!);
                    }

                    return Results.Ok(ToResponse(result.Metadata!));
                })
            .WithName("AnalyzeMedia")
            .WithTags("Media")
            .RequireRateLimiting(RateLimiterPolicy)
            .Produces<MediaAnalysisResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        return endpoints;
    }

    private static IResult CreateProblem(string errorCode)
    {
        var (status, title) = errorCode switch
        {
            "invalid_request" =>
                (StatusCodes.Status400BadRequest, "Invalid request body"),
            MediaUrlValidationErrorCodes.InvalidUrl =>
                (StatusCodes.Status400BadRequest, "Invalid media URL"),
            MediaUrlValidationErrorCodes.UnsupportedScheme =>
                (StatusCodes.Status400BadRequest, "Unsupported URL scheme"),
            MediaUrlValidationErrorCodes.EmbeddedCredentials =>
                (StatusCodes.Status400BadRequest, "Embedded credentials are not allowed"),
            MediaUrlValidationErrorCodes.UnsupportedPort =>
                (StatusCodes.Status400BadRequest, "Unsupported URL port"),
            MediaUrlValidationErrorCodes.UnsafeDestination =>
                (StatusCodes.Status400BadRequest, "Unsafe network destination"),
            MediaUrlValidationErrorCodes.UnsupportedPlatform =>
                (StatusCodes.Status422UnprocessableEntity, "Unsupported media platform"),
            MediaUrlValidationErrorCodes.DnsResolutionFailed =>
                (StatusCodes.Status422UnprocessableEntity, "Media host could not be resolved"),
            MediaExtractionErrorCodes.CollectionNotSupported =>
                (StatusCodes.Status422UnprocessableEntity, "Collections are not supported"),
            MediaExtractionErrorCodes.ExtractorFailed =>
                (StatusCodes.Status422UnprocessableEntity, "Media metadata could not be extracted"),
            MediaExtractionErrorCodes.ToolUnavailable =>
                (StatusCodes.Status503ServiceUnavailable, "Metadata extractor is unavailable"),
            MediaExtractionErrorCodes.TimedOut =>
                (StatusCodes.Status504GatewayTimeout, "Metadata extraction timed out"),
            MediaExtractionErrorCodes.OutputTooLarge =>
                (StatusCodes.Status502BadGateway, "Metadata extractor output exceeded the limit"),
            MediaExtractionErrorCodes.InvalidOutput =>
                (StatusCodes.Status502BadGateway, "Metadata extractor returned invalid output"),
            _ => (StatusCodes.Status500InternalServerError, "Media analysis failed")
        };

        return Results.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = errorCode });
    }

    private static MediaAnalysisResponse ToResponse(MediaMetadata metadata) =>
        new(
            metadata.Id,
            metadata.Source.Platform.ToString(),
            metadata.Extractor,
            metadata.Title,
            metadata.Description,
            metadata.DurationSeconds,
            metadata.ThumbnailUrl?.AbsoluteUri,
            metadata.Formats.Select(ToResponse).ToArray());

    private static MediaFormatResponse ToResponse(MediaFormat format) =>
        new(
            format.Id,
            format.Extension,
            format.Protocol,
            format.Width,
            format.Height,
            format.FramesPerSecond,
            format.VideoCodec,
            format.AudioCodec,
            format.TotalBitrateKbps,
            format.AudioBitrateKbps,
            format.FileSizeBytes,
            format.HasVideo,
            format.HasAudio);
}