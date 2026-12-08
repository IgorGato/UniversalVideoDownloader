using System.Diagnostics;
using System.Text;

using UniversalVideoDownloader.Application.Processes;

namespace UniversalVideoDownloader.Infrastructure.Processes;

public sealed class ExternalProcessRunner : IExternalProcessRunner
{
    public async Task<ExternalProcessResult> RunAsync(
        ExternalProcessRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        if (!File.Exists(request.ExecutablePath))
        {
            return FailedToStart("executable_not_found");
        }

        using var process = new Process
        {
            StartInfo = CreateStartInfo(request),
            EnableRaisingEvents = true
        };

        try
        {
            if (!process.Start())
            {
                return FailedToStart("process_not_started");
            }
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return FailedToStart("process_start_failed");
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(request.Timeout);

        var outputLimitExceeded = 0;
        void CancelForOutputLimit()
        {
            Interlocked.Exchange(ref outputLimitExceeded, 1);
            timeoutSource.Cancel();
        }

        var standardOutputTask = ReadBoundedAsync(
            process.StandardOutput,
            request.MaximumStandardOutputCharacters,
            CancelForOutputLimit,
            timeoutSource.Token);
        var standardErrorTask = ReadBoundedAsync(
            process.StandardError,
            request.MaximumStandardErrorCharacters,
            CancelForOutputLimit,
            timeoutSource.Token);

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
            var outputs = await Task.WhenAll(standardOutputTask, standardErrorTask);

            return new ExternalProcessResult(
                ExternalProcessOutcome.Completed,
                process.ExitCode,
                outputs[0],
                outputs[1],
                ErrorCode: null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            await TryTerminateProcessTreeAsync(process);

            return Volatile.Read(ref outputLimitExceeded) == 1
                ? new ExternalProcessResult(
                    ExternalProcessOutcome.OutputLimitExceeded,
                    ExitCode: null,
                    StandardOutput: string.Empty,
                    StandardError: string.Empty,
                    ErrorCode: "output_limit_exceeded")
                : new ExternalProcessResult(
                    ExternalProcessOutcome.TimedOut,
                    ExitCode: null,
                    StandardOutput: string.Empty,
                    StandardError: string.Empty,
                    ErrorCode: "process_timeout");
        }
        catch (ProcessOutputLimitException)
        {
            await TryTerminateProcessTreeAsync(process);
            return new ExternalProcessResult(
                ExternalProcessOutcome.OutputLimitExceeded,
                ExitCode: null,
                StandardOutput: string.Empty,
                StandardError: string.Empty,
                ErrorCode: "output_limit_exceeded");
        }
        catch (OperationCanceledException)
        {
            await TryTerminateProcessTreeAsync(process);
            throw;
        }
    }

    private static void ValidateRequest(ExternalProcessRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.ExecutablePath))
        {
            throw new ArgumentException("An executable path is required.", nameof(request));
        }

        if (request.Timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "The process timeout must be positive.");
        }

        if (request.MaximumStandardOutputCharacters <= 0 || request.MaximumStandardErrorCharacters <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Process output limits must be positive.");
        }

        if (request.WorkingDirectory is not null &&
            (!Path.IsPathFullyQualified(request.WorkingDirectory) ||
             !Directory.Exists(request.WorkingDirectory)))
        {
            throw new ArgumentException(
                "The process working directory must be an existing absolute path.",
                nameof(request));
        }
    }

    private static ProcessStartInfo CreateStartInfo(ExternalProcessRequest request)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.ExecutablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        if (request.WorkingDirectory is not null)
        {
            startInfo.WorkingDirectory = request.WorkingDirectory;
        }

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private static async Task<string> ReadBoundedAsync(
        StreamReader reader,
        int maximumCharacters,
        Action onOutputLimitExceeded,
        CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        var output = new StringBuilder(Math.Min(maximumCharacters, 16 * 1024));

        while (true)
        {
            var charactersRead = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (charactersRead == 0)
            {
                return output.ToString();
            }

            if (output.Length + charactersRead > maximumCharacters)
            {
                onOutputLimitExceeded();
                throw new ProcessOutputLimitException();
            }

            output.Append(buffer, 0, charactersRead);
        }
    }

    private static async Task TryTerminateProcessTreeAsync(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The process may have exited between the state check and the kill request.
        }
    }

    private static ExternalProcessResult FailedToStart(string errorCode) =>
        new(
            ExternalProcessOutcome.StartFailed,
            ExitCode: null,
            StandardOutput: string.Empty,
            StandardError: string.Empty,
            errorCode);

    private sealed class ProcessOutputLimitException : Exception;
}