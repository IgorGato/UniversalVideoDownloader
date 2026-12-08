using UniversalVideoDownloader.Application.Processes;
using UniversalVideoDownloader.Infrastructure.Processes;

namespace UniversalVideoDownloader.IntegrationTests.Processes;

public sealed class ExternalProcessRunnerTests
{
    [Fact]
    public async Task RunAsync_ReturnsStartFailed_WhenExecutableDoesNotExist()
    {
        var runner = new ExternalProcessRunner();
        var request = new ExternalProcessRequest(
            Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.exe"),
            [],
            TimeSpan.FromSeconds(1),
            MaximumStandardOutputCharacters: 1024,
            MaximumStandardErrorCharacters: 1024);

        var result = await runner.RunAsync(request, CancellationToken.None);

        Assert.Equal(ExternalProcessOutcome.StartFailed, result.Outcome);
        Assert.Equal("executable_not_found", result.ErrorCode);
    }
}