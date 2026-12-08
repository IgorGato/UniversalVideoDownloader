using System.Threading.RateLimiting;

using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

using UniversalVideoDownloader.Api.Configuration;
using UniversalVideoDownloader.Api.Downloads;
using UniversalVideoDownloader.Api.Endpoints;
using UniversalVideoDownloader.Application.Diagnostics;
using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Application.Media;
using UniversalVideoDownloader.Application.Processes;
using UniversalVideoDownloader.Application.Security;
using UniversalVideoDownloader.Contracts.Diagnostics;
using UniversalVideoDownloader.Infrastructure.Diagnostics;
using UniversalVideoDownloader.Infrastructure.Downloads;
using UniversalVideoDownloader.Infrastructure.Media;
using UniversalVideoDownloader.Infrastructure.Processes;
using UniversalVideoDownloader.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.Configure<ExternalToolOptions>(
    builder.Configuration.GetSection(ExternalToolOptions.SectionName));
builder.Services.Configure<DownloadOptions>(
    builder.Configuration.GetSection(DownloadOptions.SectionName));
builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "local-web-client",
        policy => policy
            .WithOrigins("http://localhost:5253", "https://localhost:7158")
            .AllowAnyHeader()
            .AllowAnyMethod());
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IExternalProcessRunner, ExternalProcessRunner>();
builder.Services.AddSingleton<IExternalToolProbe, ExternalToolProbe>();
builder.Services.AddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
builder.Services.AddSingleton<IMediaUrlValidator, MediaUrlValidator>();
builder.Services.AddSingleton<OutboundDestinationPolicy>();
builder.Services.AddSingleton<IOutboundProxySessionFactory, LoopbackOutboundProxySessionFactory>();
builder.Services.AddSingleton<IMediaMetadataExtractor>(services =>
{
    var environment = services.GetRequiredService<IWebHostEnvironment>();
    var options = services.GetRequiredService<IOptions<ExternalToolOptions>>().Value;
    var timeoutSeconds = Math.Clamp(options.MetadataTimeoutSeconds, 1, 300);

    return new YtDlpMetadataExtractor(
        services.GetRequiredService<IExternalProcessRunner>(),
        services.GetRequiredService<IOutboundProxySessionFactory>(),
        ResolvePath(environment.ContentRootPath, options.YtDlpPath),
        TimeSpan.FromSeconds(timeoutSeconds));
});
builder.Services.AddSingleton<IMediaAnalysisService, MediaAnalysisService>();
builder.Services.AddSingleton<IMediaDownloader>(services =>
{
    var environment = services.GetRequiredService<IWebHostEnvironment>();
    var toolOptions = services.GetRequiredService<IOptions<ExternalToolOptions>>().Value;
    var downloadOptions = services.GetRequiredService<IOptions<DownloadOptions>>().Value;
    var timeoutMinutes = Math.Clamp(downloadOptions.TimeoutMinutes, 1, 24 * 60);
    var maximumOutputBytes = Math.Clamp(
        downloadOptions.MaximumOutputBytes,
        1L * 1024 * 1024,
        20L * 1024 * 1024 * 1024);

    return new YtDlpMediaDownloader(
        services.GetRequiredService<IExternalProcessRunner>(),
        services.GetRequiredService<IOutboundProxySessionFactory>(),
        ResolvePath(environment.ContentRootPath, toolOptions.YtDlpPath),
        ResolvePath(environment.ContentRootPath, toolOptions.FfmpegPath),
        ResolvePath(environment.ContentRootPath, downloadOptions.OutputPath),
        TimeSpan.FromMinutes(timeoutMinutes),
        maximumOutputBytes);
});
builder.Services.AddSingleton<IDownloadJobCoordinator>(services =>
{
    var options = services.GetRequiredService<IOptions<DownloadOptions>>().Value;
    return new InMemoryDownloadJobCoordinator(
        services.GetRequiredService<IMediaUrlValidator>(),
        services.GetRequiredService<IMediaDownloader>(),
        services.GetRequiredService<TimeProvider>(),
        Math.Clamp(options.QueueCapacity, 1, 1_000));
});
builder.Services.AddHostedService<DownloadWorkerService>();
builder.Services.AddProblemDetails();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(
        MediaAnalysisEndpoints.RateLimiterPolicy,
        httpContext => RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy(
        DownloadEndpoints.CreationRateLimiterPolicy,
        httpContext => RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors("local-web-client");
app.UseRateLimiter();

app.MapGet("/", () => Results.Ok(new
{
    name = "UniversalVideoDownloader.Api",
    status = "foundation"
}));

app.MapGet(
    "/health/tools",
    async (
        IExternalToolProbe probe,
        IOptions<ExternalToolOptions> configuredOptions,
        IWebHostEnvironment environment,
        CancellationToken cancellationToken) =>
    {
        var options = configuredOptions.Value;
        var timeout = TimeSpan.FromSeconds(options.ProbeTimeoutSeconds);
        var requests = new[]
        {
            new ExternalToolProbeRequest(
                "yt-dlp",
                ResolvePath(environment.ContentRootPath, options.YtDlpPath),
                ["--version"],
                timeout),
            new ExternalToolProbeRequest(
                "ffmpeg",
                ResolvePath(environment.ContentRootPath, options.FfmpegPath),
                ["-version"],
                timeout),
            new ExternalToolProbeRequest(
                "ffprobe",
                ResolvePath(environment.ContentRootPath, options.FfprobePath),
                ["-version"],
                timeout)
        };

        var statuses = await Task.WhenAll(
            requests.Select(request => probe.ProbeAsync(request, cancellationToken)));
        var response = statuses.Select(status => new ExternalToolDiagnosticResponse(
            status.Name,
            status.Availability.ToString(),
            status.Version,
            status.ErrorCode));

        return Results.Ok(response);
    });

app.MapMediaAnalysisEndpoints();
app.MapDownloadEndpoints();

app.Run();

static string ResolvePath(string contentRootPath, string configuredPath)
{
    if (string.IsNullOrWhiteSpace(configuredPath))
    {
        return string.Empty;
    }

    return Path.IsPathFullyQualified(configuredPath)
        ? Path.GetFullPath(configuredPath)
        : Path.GetFullPath(configuredPath, contentRootPath);
}

public partial class Program;