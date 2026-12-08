using UniversalVideoDownloader.Application.Diagnostics;
using UniversalVideoDownloader.Infrastructure.Diagnostics;
using UniversalVideoDownloader.Infrastructure.Processes;

namespace UniversalVideoDownloader.IntegrationTests.Diagnostics;

public sealed class ExternalToolProbeTests
{
    [Fact]
    public async Task ProbeAsync_ReturnsMissing_WhenExecutableDoesNotExist()
    {
        var probe = new ExternalToolProbe(new ExternalProcessRunner());
        var missingPath = Path.Combine(
            Path.GetTempPath(),
            $"universal-video-downloader-missing-{Guid.NewGuid():N}.exe");
        var request = new ExternalToolProbeRequest(
            "missing-tool",
            missingPath,
            ["--version"],
            TimeSpan.FromSeconds(1));

        var result = await probe.ProbeAsync(request, CancellationToken.None);

        Assert.Equal(ExternalToolAvailability.Missing, result.Availability);
        Assert.Equal("tool_not_found", result.ErrorCode);
        Assert.Null(result.Version);
    }

    [Fact]
    public async Task ProbeAsync_RejectsNonPositiveTimeout()
    {
        var probe = new ExternalToolProbe(new ExternalProcessRunner());
        var executablePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("The current process path is unavailable.");
        var request = new ExternalToolProbeRequest(
            "invalid-timeout",
            executablePath,
            [],
            TimeSpan.Zero);

        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => probe.ProbeAsync(request, CancellationToken.None));

        Assert.Equal("request", exception.ParamName);
    }
}