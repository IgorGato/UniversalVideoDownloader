using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Contracts.Downloads;
using UniversalVideoDownloader.Domain.Downloads;

namespace UniversalVideoDownloader.IntegrationTests.Api;

public sealed class DownloadEndpointTests
{
    [Fact]
    public async Task CreateDownload_WithVideoPreset_ReturnsAcceptedJobWithoutSourceUrl()
    {
        var job = QueuedJob();
        var coordinator = new StubCoordinator(job);
        await using var factory = CreateFactory(coordinator);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/downloads",
            new CreateDownloadRequest("https://x.com/user/status/private-token", "video"));
        var json = await response.Content.ReadAsStringAsync();
        var contract = JsonSerializer.Deserialize<DownloadJobResponse>(
            json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(job.Id, contract?.Id);
        Assert.Equal("Queued", contract?.Status);
        Assert.DoesNotContain("private-token", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDownload_WithUnsupportedPreset_ReturnsProblemDetails()
    {
        await using var factory = CreateFactory(new StubCoordinator(QueuedJob()));
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/downloads",
            new CreateDownloadRequest("https://x.com/user/status/1", "raw-options"));
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("unsupported_preset", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAndCancelQueuedDownload_ReturnExpectedStatuses()
    {
        var job = QueuedJob();
        await using var factory = CreateFactory(new StubCoordinator(job));
        using var client = factory.CreateClient();

        var statusResponse = await client.GetAsync($"/api/v1/downloads/{job.Id}");
        var cancelResponse = await client.PostAsync(
            $"/api/v1/downloads/{job.Id}/cancel",
            content: null);

        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, cancelResponse.StatusCode);
    }

    [Fact]
    public async Task GetResult_WhenCompleted_ReturnsArtifact()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"uvd-{Guid.NewGuid():N}.mp4");
        await File.WriteAllBytesAsync(filePath, [1, 2, 3, 4]);
        try
        {
            var job = QueuedJob() with
            {
                Status = DownloadJobStatus.Completed,
                OutputArtifactId = Guid.NewGuid()
            };
            var artifact = new DownloadArtifact(
                job.OutputArtifactId.Value,
                filePath,
                "video/mp4",
                "video.mp4",
                4);
            await using var factory = CreateFactory(new StubCoordinator(job, artifact));
            using var client = factory.CreateClient();

            var response = await client.GetAsync($"/api/v1/downloads/{job.Id}/result");
            var bytes = await response.Content.ReadAsByteArrayAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("video/mp4", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal([1, 2, 3, 4], bytes);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    private static DownloadJobSnapshot QueuedJob() =>
        new(
            Guid.NewGuid(),
            DownloadPreset.Video,
            DownloadJobStatus.Queued,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            Version: 0,
            FailureCode: null,
            OutputArtifactId: null);

    private static WebApplicationFactory<Program> CreateFactory(IDownloadJobCoordinator coordinator) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDownloadJobCoordinator>();
                services.AddSingleton(coordinator);
            }));

    private sealed class StubCoordinator(
        DownloadJobSnapshot job,
        DownloadArtifact? artifact = null) : IDownloadJobCoordinator
    {
        public Task<DownloadEnqueueResult> EnqueueAsync(
            string? url,
            DownloadPreset preset,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(DownloadEnqueueResult.Success(job));

        public DownloadJobSnapshot? GetJob(Guid jobId) => jobId == job.Id ? job : null;

        public DownloadArtifact? GetArtifact(Guid jobId) => jobId == job.Id ? artifact : null;

        public bool Cancel(Guid jobId) => jobId == job.Id && !job.Status.Equals(DownloadJobStatus.Completed);

        public Task ProcessNextAsync(CancellationToken cancellationToken = default) =>
            Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }
}