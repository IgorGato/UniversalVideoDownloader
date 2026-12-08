# AGENTS.md

## Project scope

This directory contains the planning and, later, the source code for **UniversalVideoDownloader**. The application downloads media only when the user is authorized to do so. It must not bypass DRM, paywalls, authentication, access controls, platform restrictions, or other technical protection measures.

This directory is a standalone repository under the user's Downloads folder. Do not edit, move, delete, build, or reformat sibling directories unless the user explicitly requests it.

## Current phase

The project is in planning phase. No feature is implemented. Do not describe planned behavior as existing behavior.

Before starting implementation:

1. Confirm that this directory has been moved to, or initialized as, a dedicated Git repository.
2. Read `README.md`, `PROJECT_CONTEXT.md`, and `ROADMAP.md` completely.
3. Record material architecture decisions as ADRs under `docs/adr/`.
4. Present the plan for the next increment before changing production code.

## Language and naming

- Communicate with the user in Brazilian Portuguese.
- Write code, identifiers, project names, file names, commit messages, logs, configuration keys, and technical API documentation in English.
- User-facing text may be localized; use resource files rather than inline duplicated strings.

## Engineering rules

- Target .NET 10 LTS and enable nullable reference types and implicit usings.
- Prefer a modular monolith for the MVP. Do not introduce microservices, a message broker, Kubernetes, or distributed storage without an accepted ADR and a demonstrated requirement.
- Keep domain and application code independent from ASP.NET Core, EF Core, yt-dlp, FFmpeg, Android, and browser APIs.
- Use dependency injection at composition roots. Avoid service locator patterns and static mutable state.
- Use async APIs end to end. Every long-running operation must accept and honor a `CancellationToken` and have an explicit timeout policy.
- Invoke external tools with `ProcessStartInfo.ArgumentList`; never concatenate a command string, invoke a shell, or accept raw yt-dlp/FFmpeg arguments from clients.
- Treat URLs, file names, metadata, extractor output, cookies, headers, and downloaded files as untrusted input.
- Use structured logging. Never log cookies, authorization headers, signed URLs, tokens, or full sensitive command lines.
- Bound concurrency, output size, duration, disk use, memory use, and log retention. Clean temporary files after success, failure, timeout, and cancellation.
- Preserve failed-job diagnostics without preserving sensitive data.
- Pin tool/container versions and verify checksums or signatures where practical. Do not silently self-update production binaries.

## Network security

- Accept only explicitly supported URL schemes (`http` and `https`).
- Implement SSRF defenses before enabling remote downloads: normalize the URL, resolve DNS, reject loopback/private/link-local/multicast/reserved destinations, revalidate every redirect, mitigate DNS rebinding, restrict ports, and apply egress controls in deployment.
- The validation boundary must cover requests made by yt-dlp and FFmpeg, not only requests made by .NET code.
- Default development and self-hosted deployments to loopback access. Any public deployment requires authentication, authorization, rate limits, quotas, abuse controls, and an explicit threat-model review.

## Testing and delivery

- Work in small, reviewable increments.
- After each implementation increment, run the narrowest relevant tests, then the full solution build and test suite when feasible.
- Do not claim success when a build or test was skipped. State what was run, the result, and any environmental blocker.
- Unit-test policies, parsers, state transitions, validation, and command construction without launching real downloads.
- Integration-test process execution with controlled fake executables and HTTP behavior with local test servers. Live third-party platform tests must be opt-in and must not be the only acceptance evidence.
- Add regression tests for every fixed bug when practical.
- Keep repository changes scoped. Do not overwrite unrelated user changes or use destructive Git commands.

## Licensing and references

- Reference projects are for study unless their license is deliberately adopted and documented.
- Do not copy AGPL or GPL code into this codebase without an explicit license decision from the owner.
- Preserve required notices for redistributed binaries and dependencies. The license of the selected yt-dlp and FFmpeg distributions must be audited before release.
- Do not use project names, logos, screenshots, or branding from reference applications without permission.

## Android and browser constraints

- Implement Android share-target integration before experimenting with overlays.
- Overlay functionality must be opt-in, clearly visible, reversible, and must not inspect other apps. Accessibility services, screen capture/OCR, or undocumented app internals require a separate ADR, privacy review, store-policy review, and explicit user approval before implementation.
- Browser extensions must request the minimum host permissions and must not inject download controls on unsupported pages by default.

