# ADR-0002: Supervised external-tool processes

- Status: Accepted
- Date: 2026-12-04

## Context

yt-dlp and FFmpeg are mature tools but execute outside the .NET runtime, process untrusted remote input, emit unbounded output if unmanaged, and have release artifacts with distinct licensing obligations. Allowing clients to submit raw command-line switches would create command-injection, resource-exhaustion, and support risks.

## Decision

Run pinned yt-dlp and FFmpeg binaries as supervised child processes behind application interfaces.

- Construct arguments only with `ProcessStartInfo.ArgumentList` and `UseShellExecute = false`.
- Never invoke a shell and never concatenate a command line.
- Map typed, server-owned presets to a fixed argument set; clients cannot send arbitrary switches or output templates.
- Redirect and bound standard output/error.
- Apply cancellation, explicit timeouts, concurrency limits, and complete process-tree termination.
- Give each job an isolated working directory and atomically finalize validated artifacts.
- Redact URLs, cookies, headers, tokens, and sensitive arguments from logs.
- Pin exact tool artifacts and retain checksums and third-party license notices. Production binaries do not self-update.

For native development, verified tools may be provisioned by a repository script into a Git-ignored directory. A future container image will include pinned artifacts and their notices.

## Consequences

- Tool upgrades are deliberate and testable.
- Process supervision and progress parsing require dedicated integration tests with fake executables.
- Killing a process tree is platform-specific and must be verified on every supported host.
- A separate executable is not a complete sandbox; outbound networking and host resource controls remain necessary.

## Alternatives considered

- Embedding Python/yt-dlp in the server process: rejected because it increases runtime coupling and weakens failure isolation.
- Accepting free-form yt-dlp options: rejected for the MVP because it defeats validation and stable support contracts.
- Automatically using any executable found on `PATH`: rejected for production; explicit configured paths and version checks are required.

