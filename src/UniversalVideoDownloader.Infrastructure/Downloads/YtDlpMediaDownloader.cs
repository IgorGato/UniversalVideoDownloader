using UniversalVideoDownloader.Application.Downloads;
using UniversalVideoDownloader.Application.Processes;
using UniversalVideoDownloader.Application.Security;
using UniversalVideoDownloader.Domain.Downloads;
using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Infrastructure.Downloads;

public sealed class YtDlpMediaDownloader : IMediaDownloader
{
    private const int MaximumStandardOutputCharacters = 128 * 1024;
    private const int MaximumStandardErrorCharacters = 128 * 1024;
    private static readonly string[] AllowedOutputExtensions = [".mp4", ".mkv", ".webm", ".mov"];

    private readonly IExternalProcessRunner processRunner;
    private readonly IOutboundProxySessionFactory proxySessionFactory;
    private readonly string executablePath;
    private readonly string ffmpegPath;
    private readonly string outputRoot;
    private readonly TimeSpan timeout;
    private readonly long maximumOutputBytes;

    public YtDlpMediaDownloader(
        IExternalProcessRunner processRunner,
        IOutboundProxySessionFactory proxySessionFactory,
        string executablePath,
        string ffmpegPath,
        string outputRoot,
        TimeSpan timeout,
        long maximumOutputBytes)
    {
        if (!Path.IsPathFullyQualified(outputRoot))
        {
            throw new ArgumentException("The output root must be an absolute path.", nameof(outputRoot));
        }

        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        if (maximumOutputBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumOutputBytes));
        }

        this.processRunner = processRunner;
        this.proxySessionFactory = proxySessionFactory;
        this.executablePath = executablePath;
        this.ffmpegPath = ffmpegPath;
        this.outputRoot = Path.GetFullPath(outputRoot).TrimEnd(Path.DirectorySeparatorChar);
        this.timeout = timeout;
        this.maximumOutputBytes = maximumOutputBytes;
    }

    public async Task<MediaDownloadResult> DownloadAsync(
        Guid jobId,
        NormalizedMediaUrl source,
        DownloadPreset preset,
        CancellationToken cancellationToken = default)
    {
        if (jobId == Guid.Empty)
        {
            throw new ArgumentException("A download job ID cannot be empty.", nameof(jobId));
        }

        ArgumentNullException.ThrowIfNull(source);
        if (preset != DownloadPreset.Video)
        {
            return MediaDownloadResult.Failure(DownloadErrorCodes.Failed);
        }

        Directory.CreateDirectory(outputRoot);
        var jobDirectory = GetJobDirectory(jobId);
        Directory.CreateDirectory(jobDirectory);

        try
        {
            await using var proxySession = await proxySessionFactory.StartAsync(cancellationToken);
            var request = new ExternalProcessRequest(
                executablePath,
                BuildArguments(source, proxySession.ProxyUri),
                timeout,
                MaximumStandardOutputCharacters,
                MaximumStandardErrorCharacters,
                jobDirectory);
            var result = await processRunner.RunAsync(request, cancellationToken);

            if (result.Outcome == ExternalProcessOutcome.StartFailed)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.ToolUnavailable);
            }

            if (result.Outcome == ExternalProcessOutcome.TimedOut)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.TimedOut);
            }

            if (result.Outcome == ExternalProcessOutcome.OutputLimitExceeded)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.Failed);
            }

            if (result.ExitCode != 0)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.Failed);
            }

            var outputFiles = Directory
                .EnumerateFiles(jobDirectory, "*", SearchOption.TopDirectoryOnly)
                .Where(path => AllowedOutputExtensions.Contains(
                    Path.GetExtension(path),
                    StringComparer.OrdinalIgnoreCase))
                .ToArray();
            if (outputFiles.Length != 1)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.InvalidOutput);
            }

            var outputPath = Path.GetFullPath(outputFiles[0]);
            if (!Path.GetDirectoryName(outputPath)!.Equals(jobDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.InvalidOutput);
            }

            var file = new FileInfo(outputPath);
            if (!file.Exists || file.Length <= 0)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.InvalidOutput);
            }

            if (file.Length > maximumOutputBytes)
            {
                return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.OutputTooLarge);
            }

            var extension = file.Extension.ToLowerInvariant();
            var artifact = new DownloadArtifact(
                Guid.NewGuid(),
                outputPath,
                GetContentType(extension),
                $"{jobId:N}{extension}",
                file.Length);
            return MediaDownloadResult.Success(artifact);
        }
        catch (OperationCanceledException)
        {
            await DeleteJobDirectoryAsync(jobDirectory);
            throw;
        }
        catch (IOException)
        {
            return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.Failed);
        }
        catch (UnauthorizedAccessException)
        {
            return await FailAndCleanAsync(jobDirectory, DownloadErrorCodes.Failed);
        }
    }

    private IReadOnlyList<string> BuildArguments(NormalizedMediaUrl source, Uri proxyUri) =>
    [
        "--ignore-config",
        "--no-playlist",
        "--no-progress",
        "--no-warnings",
        "--proxy",
        proxyUri.AbsoluteUri,
        "--socket-timeout",
        "20",
        "--extractor-retries",
        "2",
        "--retries",
        "2",
        "--fragment-retries",
        "2",
        "--max-filesize",
        maximumOutputBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
        "--ies",
        GetAllowedExtractors(source.Platform),
        "--ffmpeg-location",
        ffmpegPath,
        "--format",
        "bv*+ba/b",
        "--merge-output-format",
        "mp4",
        "--remux-video",
        "mp4",
        "--output",
        "media.%(ext)s",
        "--",
        source.Uri.AbsoluteUri
    ];

    private string GetJobDirectory(Guid jobId)
    {
        var jobDirectory = Path.GetFullPath(Path.Combine(outputRoot, jobId.ToString("N")));
        var parent = Directory.GetParent(jobDirectory)?.FullName;
        if (!outputRoot.Equals(parent, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The job directory escaped the configured output root.");
        }

        return jobDirectory;
    }

    private async Task<MediaDownloadResult> FailAndCleanAsync(string jobDirectory, string errorCode)
    {
        await DeleteJobDirectoryAsync(jobDirectory);
        return MediaDownloadResult.Failure(errorCode);
    }

    private async Task DeleteJobDirectoryAsync(string jobDirectory)
    {
        var parent = Directory.GetParent(Path.GetFullPath(jobDirectory))?.FullName;
        if (!outputRoot.Equals(parent, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (Directory.Exists(jobDirectory))
        {
            await Task.Run(() => Directory.Delete(jobDirectory, recursive: true));
        }
    }

    private static string GetAllowedExtractors(MediaPlatform platform) => platform switch
    {
        MediaPlatform.Instagram => "Instagram,InstagramIOS",
        MediaPlatform.Twitter => "twitter,twitter:shortener,twitter:card,twitter:amplify",
        MediaPlatform.TikTok => "TikTok",
        MediaPlatform.Reddit => "Reddit",
        MediaPlatform.Wikimedia => "Generic",
        _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, "Unsupported media platform.")
    };

    private static string GetContentType(string extension) => extension switch
    {
        ".mp4" => "video/mp4",
        ".webm" => "video/webm",
        ".mkv" => "video/x-matroska",
        ".mov" => "video/quicktime",
        _ => "application/octet-stream"
    };
}