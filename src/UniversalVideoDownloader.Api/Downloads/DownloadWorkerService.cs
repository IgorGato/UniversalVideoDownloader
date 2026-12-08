using Microsoft.Extensions.Options;

using UniversalVideoDownloader.Api.Configuration;
using UniversalVideoDownloader.Application.Downloads;

namespace UniversalVideoDownloader.Api.Downloads;

public sealed class DownloadWorkerService(
    IDownloadJobCoordinator coordinator,
    IOptions<DownloadOptions> configuredOptions,
    ILogger<DownloadWorkerService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var concurrency = Math.Clamp(configuredOptions.Value.ConcurrentJobs, 1, 8);
        return Task.WhenAll(Enumerable.Range(0, concurrency).Select(
            _ => RunWorkerAsync(stoppingToken)));
    }

    private async Task RunWorkerAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await coordinator.ProcessNextAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "A download worker failed while processing a job.");
            }
        }
    }
}