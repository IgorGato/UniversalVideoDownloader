using UniversalVideoDownloader.Application.Diagnostics;
using UniversalVideoDownloader.Application.Processes;

namespace UniversalVideoDownloader.Infrastructure.Diagnostics;

public sealed class ExternalToolProbe(IExternalProcessRunner processRunner) : IExternalToolProbe
{
    private const int MaximumOutputCharacters = 16 * 1024;

    public async Task<ExternalToolStatus> ProbeAsync(
        ExternalToolProbeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.ExecutablePath) || !File.Exists(request.ExecutablePath))
        {
            return new ExternalToolStatus(
                request.Name,
                ExternalToolAvailability.Missing,
                Version: null,
                ErrorCode: "tool_not_found");
        }

        var processRequest = new ExternalProcessRequest(
            request.ExecutablePath,
            request.VersionArguments,
            request.Timeout,
            MaximumOutputCharacters,
            MaximumOutputCharacters);
        var result = await processRunner.RunAsync(processRequest, cancellationToken);

        return result.Outcome switch
        {
            ExternalProcessOutcome.TimedOut => new ExternalToolStatus(
                request.Name,
                ExternalToolAvailability.TimedOut,
                Version: null,
                ErrorCode: "probe_timeout"),
            ExternalProcessOutcome.OutputLimitExceeded => Failed(request.Name, "output_limit_exceeded"),
            ExternalProcessOutcome.StartFailed => Failed(request.Name, "process_start_failed"),
            ExternalProcessOutcome.Completed when result.ExitCode != 0 => Failed(request.Name, "nonzero_exit_code"),
            ExternalProcessOutcome.Completed => new ExternalToolStatus(
                request.Name,
                ExternalToolAvailability.Available,
                FirstNonEmptyLine(result.StandardOutput) ?? FirstNonEmptyLine(result.StandardError),
                ErrorCode: null),
            _ => Failed(request.Name, "probe_failed")
        };
    }

    private static string? FirstNonEmptyLine(string value)
    {
        using var reader = new StringReader(value);

        while (reader.ReadLine() is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                return line.Trim();
            }
        }

        return null;
    }

    private static ExternalToolStatus Failed(string name, string errorCode) =>
        new(name, ExternalToolAvailability.Failed, Version: null, errorCode);
}