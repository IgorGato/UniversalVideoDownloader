using System.Text.Json;

using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Contracts.Downloads;
using UniversalVideoDownloader.Domain.Downloads;

namespace UniversalVideoDownloader.Api.Endpoints;

public static class DownloadEndpoints
{
    public const string CreationRateLimiterPolicy = "download-creation";

    public static IEndpointRouteBuilder MapDownloadEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
                "/api/v1/downloads",
                async (
                    HttpRequest httpRequest,
                    IDownloadJobCoordinator coordinator,
                    CancellationToken cancellationToken) =>
                {
                    CreateDownloadRequest? request;
                    try
                    {
                        request = await httpRequest.ReadFromJsonAsync<CreateDownloadRequest>(cancellationToken);
                    }
                    catch (JsonException)
                    {
                        return CreateProblem(StatusCodes.Status400BadRequest, "invalid_request", "Invalid request body");
                    }

                    if (request is null)
                    {
                        return CreateProblem(StatusCodes.Status400BadRequest, "invalid_request", "Invalid request body");
                    }

                    if (!string.Equals(request.Preset, "video", StringComparison.OrdinalIgnoreCase))
                    {
                        return CreateProblem(
                            StatusCodes.Status422UnprocessableEntity,
                            "unsupported_preset",
                            "Only the video preset is currently supported");
                    }

                    var result = await coordinator.EnqueueAsync(
                        request.Url,
                        DownloadPreset.Video,
                        cancellationToken);
                    if (!result.IsSuccess)
                    {
                        return MapEnqueueFailure(result.ErrorCode!);
                    }

                    var response = ToResponse(result.Job!);
                    return Results.Accepted(response.StatusUrl, response);
                })
            .WithName("CreateDownload")
            .WithTags("Downloads")
            .RequireRateLimiting(CreationRateLimiterPolicy)
            .Produces<DownloadJobResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        endpoints.MapGet(
                "/api/v1/downloads/{jobId:guid}",
                (Guid jobId, IDownloadJobCoordinator coordinator) =>
                {
                    var job = coordinator.GetJob(jobId);
                    return job is null
                        ? CreateProblem(StatusCodes.Status404NotFound, "download_not_found", "Download job not found")
                        : Results.Ok(ToResponse(job));
                })
            .WithName("GetDownload")
            .WithTags("Downloads")
            .Produces<DownloadJobResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost(
                "/api/v1/downloads/{jobId:guid}/cancel",
                (Guid jobId, IDownloadJobCoordinator coordinator) =>
                {
                    var job = coordinator.GetJob(jobId);
                    if (job is null)
                    {
                        return CreateProblem(
                            StatusCodes.Status404NotFound,
                            "download_not_found",
                            "Download job not found");
                    }

                    if (!coordinator.Cancel(jobId))
                    {
                        return CreateProblem(
                            StatusCodes.Status409Conflict,
                            "download_not_cancellable",
                            "Download job can no longer be cancelled");
                    }

                    return Results.Accepted($"/api/v1/downloads/{jobId}");
                })
            .WithName("CancelDownload")
            .WithTags("Downloads")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapGet(
                "/api/v1/downloads/{jobId:guid}/result",
                (Guid jobId, IDownloadJobCoordinator coordinator) =>
                {
                    var job = coordinator.GetJob(jobId);
                    if (job is null)
                    {
                        return CreateProblem(
                            StatusCodes.Status404NotFound,
                            "download_not_found",
                            "Download job not found");
                    }

                    var artifact = coordinator.GetArtifact(jobId);
                    if (artifact is null || !File.Exists(artifact.FilePath))
                    {
                        return CreateProblem(
                            StatusCodes.Status409Conflict,
                            "download_not_ready",
                            "Download result is not available");
                    }

                    return Results.File(
                        artifact.FilePath,
                        artifact.ContentType,
                        artifact.DownloadFileName,
                        enableRangeProcessing: true);
                })
            .WithName("GetDownloadResult")
            .WithTags("Downloads")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static IResult MapEnqueueFailure(string errorCode) => errorCode switch
    {
        MediaUrlValidationErrorCodes.InvalidUrl or
        MediaUrlValidationErrorCodes.UnsupportedScheme or
        MediaUrlValidationErrorCodes.EmbeddedCredentials or
        MediaUrlValidationErrorCodes.UnsupportedPort or
        MediaUrlValidationErrorCodes.UnsafeDestination =>
            CreateProblem(StatusCodes.Status400BadRequest, errorCode, "Invalid or unsafe media URL"),
        MediaUrlValidationErrorCodes.UnsupportedPlatform or
        MediaUrlValidationErrorCodes.DnsResolutionFailed =>
            CreateProblem(StatusCodes.Status422UnprocessableEntity, errorCode, "Media URL cannot be downloaded"),
        DownloadErrorCodes.QueueFull =>
            CreateProblem(StatusCodes.Status503ServiceUnavailable, errorCode, "Download queue is full"),
        _ => CreateProblem(StatusCodes.Status500InternalServerError, "download_enqueue_failed", "Download job could not be created")
    };

    private static DownloadJobResponse ToResponse(DownloadJobSnapshot job)
    {
        var statusUrl = $"/api/v1/downloads/{job.Id}";
        var resultUrl = job.Status == DownloadJobStatus.Completed
            ? $"{statusUrl}/result"
            : null;
        return new DownloadJobResponse(
            job.Id,
            job.Preset.ToString(),
            job.Status.ToString(),
            job.CreatedAt,
            job.UpdatedAt,
            job.Version,
            job.FailureCode,
            statusUrl,
            resultUrl);
    }

    private static IResult CreateProblem(int status, string code, string title) =>
        Results.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}