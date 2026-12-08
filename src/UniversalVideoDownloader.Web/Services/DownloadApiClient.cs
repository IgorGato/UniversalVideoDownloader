using System.Net.Http.Json;
using System.Text.Json;

using UniversalVideoDownloader.Contracts.Downloads;
using UniversalVideoDownloader.Contracts.Media;

namespace UniversalVideoDownloader.Web.Services;

public sealed class DownloadApiClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<MediaAnalysisResponse> AnalyzeAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "api/v1/media/analyze",
            new AnalyzeMediaRequest(url),
            cancellationToken);
        return await ReadAsync<MediaAnalysisResponse>(response, cancellationToken);
    }

    public async Task<DownloadJobResponse> CreateDownloadAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "api/v1/downloads",
            new CreateDownloadRequest(url, "video"),
            cancellationToken);
        return await ReadAsync<DownloadJobResponse>(response, cancellationToken);
    }

    public async Task<DownloadJobResponse> GetDownloadAsync(
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync(
            $"api/v1/downloads/{jobId}",
            cancellationToken);
        return await ReadAsync<DownloadJobResponse>(response, cancellationToken);
    }

    public async Task CancelDownloadAsync(
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsync(
            $"api/v1/downloads/{jobId}/cancel",
            content: null,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync(response, cancellationToken);
        }
    }

    public Uri GetResultUri(Guid jobId) =>
        new(httpClient.BaseAddress!, $"api/v1/downloads/{jobId}/result");

    private static async Task<T> ReadAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync(response, cancellationToken);
        }

        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        return value ?? throw new ApiCallException(
            "A API retornou uma resposta vazia.",
            "empty_response",
            (int)response.StatusCode);
    }

    private static async Task<ApiCallException> CreateExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);
            var root = document.RootElement;
            var title = root.TryGetProperty("title", out var titleElement)
                ? titleElement.GetString()
                : null;
            var code = root.TryGetProperty("code", out var codeElement)
                ? codeElement.GetString()
                : null;
            return new ApiCallException(
                title ?? "Não foi possível concluir a solicitação.",
                code,
                (int)response.StatusCode);
        }
        catch (JsonException)
        {
            return new ApiCallException(
                "A API retornou um erro inesperado.",
                errorCode: null,
                (int)response.StatusCode);
        }
    }
}