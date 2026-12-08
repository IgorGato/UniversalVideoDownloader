using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Contracts.Media;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.IntegrationTests.Api;

public sealed class MediaAnalysisEndpointTests
{
    [Fact]
    public async Task Analyze_WhenServiceSucceeds_ReturnsPublicContractWithoutSourceUrl()
    {
        var source = new NormalizedMediaUrl(
            new Uri("https://www.reddit.com/r/videos/comments/secret"),
            MediaPlatform.Reddit);
        var metadata = new MediaMetadata(
            "post-1",
            source,
            "Reddit",
            "Authorized example",
            "Description",
            14.5,
            new Uri("https://cdn.example/thumbnail.jpg"),
            [new MediaFormat(
                "720p",
                "mp4",
                "https",
                1280,
                720,
                30,
                "h264",
                "aac",
                1800,
                128,
                1_024_000,
                HasVideo: true,
                HasAudio: true)]);
        await using var factory = CreateFactory(MediaAnalysisResult.Success(metadata));
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/media/analyze",
            new AnalyzeMediaRequest(source.Uri.AbsoluteUri));
        var json = await response.Content.ReadAsStringAsync();
        var contract = JsonSerializer.Deserialize<MediaAnalysisResponse>(
            json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(contract);
        Assert.Equal("post-1", contract.Id);
        Assert.Equal("Reddit", contract.Platform);
        Assert.Single(contract.Formats);
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(MediaUrlValidationErrorCodes.InvalidUrl, HttpStatusCode.BadRequest)]
    [InlineData(MediaUrlValidationErrorCodes.UnsupportedPlatform, HttpStatusCode.UnprocessableEntity)]
    [InlineData(MediaExtractionErrorCodes.ToolUnavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(MediaExtractionErrorCodes.TimedOut, HttpStatusCode.GatewayTimeout)]
    [InlineData(MediaExtractionErrorCodes.InvalidOutput, HttpStatusCode.BadGateway)]
    public async Task Analyze_WhenServiceFails_ReturnsProblemDetails(
        string errorCode,
        HttpStatusCode expectedStatus)
    {
        await using var factory = CreateFactory(MediaAnalysisResult.Failure(errorCode));
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/media/analyze",
            new AnalyzeMediaRequest("https://example.invalid/private-value"));
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(errorCode, document.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("private-value", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Analyze_WhenJsonIsMalformed_ReturnsSafeProblemDetails()
    {
        await using var factory = CreateFactory(MediaAnalysisResult.Failure("not_used"));
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/v1/media/analyze",
            new StringContent("{\"url\":\"secret-token", Encoding.UTF8, "application/json"));
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", document.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("secret-token", json, StringComparison.OrdinalIgnoreCase);
    }

    private static WebApplicationFactory<Program> CreateFactory(MediaAnalysisResult result) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IMediaAnalysisService>();
                services.AddSingleton<IMediaAnalysisService>(new StubMediaAnalysisService(result));
            }));

    private sealed class StubMediaAnalysisService(MediaAnalysisResult result) : IMediaAnalysisService
    {
        public Task<MediaAnalysisResult> AnalyzeAsync(
            string? url,
            CancellationToken cancellationToken = default) => Task.FromResult(result);
    }
}