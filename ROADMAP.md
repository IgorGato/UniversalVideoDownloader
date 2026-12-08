# Roadmap

This roadmap is incremental. A phase starts only when its prerequisites are met, and each implementation increment ends with a build and relevant automated tests. Dates are intentionally omitted until the workspace and product decisions are resolved.

## Phase 0 — Repository and decisions

Status: **complete as of 2026-12-04**. The repository, .NET 10 foundation, baseline projects, central package management, MIT license, initial ADRs, pinned and verified Windows development tools, dependency diagnostics, build, automated tests, and loopback API smoke test are complete.

Goal: establish a reproducible, legally understood development baseline.

- Move or recreate this planning directory as a dedicated Git repository.
- Choose the product license and document third-party distribution obligations.
- Install and pin .NET 10 SDK; add `global.json`, `Directory.Build.props`, and central package management.
- Decide whether the MVP is strictly local/self-hosted or internet-accessible.
- Decide output retention, maximum file size/duration, concurrency defaults, and supported operating systems/architectures.
- Audit and select exact yt-dlp and FFmpeg distributions, versions, checksums, and licenses.
- Create ADRs for architecture, process execution, persistence/queue recovery, and URL/egress security.

Exit criteria:

- A clean Git repository contains only this project.
- `dotnet --info` reports the pinned compatible SDK.
- An empty solution builds and its smoke test passes.
- The open decisions marked as MVP blockers in `PROJECT_CONTEXT.md` are resolved.

## Phase 1 — Safe media-analysis vertical slice

Status: **complete for the local Phase 1 vertical slice as of 2026-12-04**. URL normalization and host allowlisting, DNS/IP rejection, supervised yt-dlp metadata extraction, a per-operation controlled HTTP/HTTPS proxy, the versioned analysis endpoint, rate limiting, Problem Details, and deterministic automated tests are implemented. Production deny-by-default direct egress remains a container release gate.

Goal: submit one URL and receive normalized metadata without downloading a file.

- Create Domain, Application, Contracts, Infrastructure, API, and test projects.
- Implement typed configuration and startup dependency checks.
- Implement strict URL normalization and SSRF/redirect policy.
- Wrap yt-dlp metadata extraction with `ProcessStartInfo.ArgumentList`, cancellation, timeout, bounded output capture, and sanitized structured logs.
- Parse stable JSON output into internal contracts while preserving unknown formats safely.
- Expose one versioned analysis endpoint with Problem Details errors.
- Add unit, fake-process integration, and local HTTP security tests.

Exit criteria:

- The solution builds with warnings treated according to the repository policy.
- Automated tests cover valid input, invalid scheme, private/reserved destinations, redirects, timeout, cancellation, malformed extractor JSON, and missing tool dependencies.
- No raw client arguments reach yt-dlp.

Current release gate: yt-dlp HTTP and HTTPS traffic is validated by a controlled proxy that connects to the vetted IP address. Production deployment must additionally prevent direct child-process egress around the proxy. See `docs/security/phase-1-threat-model.md`.

## Phase 2 — MVP download engine

Status: **in progress as of 2026-12-04**. The domain job state machine, bounded in-memory queue, two background workers, server-owned video preset, supervised yt-dlp execution, isolated output directories, cancellation, status/result endpoints, size/timeout limits, deterministic tests, and a successful CC0 live-download verification are implemented. SQLite durability, restart recovery, progress reporting, MP3, and retention cleanup remain.

Goal: reliably execute, monitor, cancel, and recover download jobs.

- Model the download job state machine and idempotent transitions.
- Add SQLite migrations and repositories.
- Add a bounded in-process queue with database-backed recovery after restart.
- Implement video download and MP3 extraction presets; do not expose arbitrary command options.
- Supervise yt-dlp and FFmpeg processes, parse progress, enforce resource policies, and terminate process trees on cancellation/timeout.
- Use per-job working directories and atomic finalization; sanitize user-visible file names.
- Add cleanup for temporary and expired output files.
- Expose create/status/cancel/result/history endpoints and SignalR progress.
- Add health/readiness checks for storage, database, yt-dlp, and FFmpeg.

Exit criteria:

- All MVP engine acceptance criteria below pass.
- Restart recovery does not duplicate a completed download and moves interrupted jobs to a deterministic recoverable state.
- Concurrency and disk quotas are demonstrably enforced.

## Phase 3 — Blazor web MVP

Status: **first usable slice anticipated on 2026-12-04**. The Blazor WebAssembly client now provides the URL-first happy path: analysis, metadata/thumbnail preview, an explicit authorization confirmation, creation of the server-owned video job, HTTP status polling, cancellation, safe error states, and completed-file retrieval. History, format/preset selection, percentage progress, SignalR, component/end-to-end tests, and container packaging remain in the full Phase 3 scope. This slice intentionally consumes the current non-durable Phase 2 API and does not imply that Phase 2 is complete.

Goal: deliver the first usable single-user, self-hosted product.

- Build accessible URL input, metadata preview, safe format selection, progress, cancellation, result retrieval, history, and error states.
- Reconnect SignalR with HTTP polling fallback.
- Clearly disclose authorization/copyright responsibility before a job is submitted.
- Add component tests and an end-to-end happy path using controlled test media.
- Package a production Docker image only after the native flow passes.
- Run the container as a non-root user with read-only application filesystem and explicit data/output volumes where feasible.

Exit criteria:

- Every MVP acceptance criterion passes natively and in the supported container deployment.
- Setup, data paths, quotas, update process, backups, logs, and dependency licenses are documented.

## Phase 4 — Images, GIFs, and carousels

Goal: extend the domain beyond one audio/video artifact.

- Model a post as one or more media items instead of forcing all results into a video model.
- Add image/GIF/carousel extraction where yt-dlp provides reliable metadata.
- Define ZIP or multi-file delivery semantics and partial-failure behavior.
- Add fixtures and contract tests per supported platform class.

This phase remains separate because carousel semantics and extractor support vary substantially by site.

## Phase 5 — Android share integration

Goal: make Android useful without inspecting other applications.

- Create the .NET MAUI Android client as a thin API client.
- Register a share target for `ACTION_SEND` text URLs.
- Show the received URL for confirmation and allow preset selection before submission.
- Add foreground notifications for user-initiated job progress where Android requires them.
- Store server credentials using platform secure storage if remote access is enabled.
- Test lifecycle recreation, offline behavior, deep links, cancellation, and malicious share payloads.

Exit criteria:

- A user can share an authorized public post URL from a supported app to UniversalVideoDownloader and explicitly start a job.
- The app works without overlay or accessibility permission.

## Phase 6 — Overlay feasibility experiment

Goal: determine whether a compliant, privacy-preserving overlay adds value.

- Prototype only an opt-in floating action that opens/pastes an explicitly supplied URL.
- Perform a Google Play policy, privacy, accessibility, battery, and OEM compatibility review.
- Do not use Accessibility Service, screen scraping, OCR, clipboard polling, or undocumented APIs without a new ADR and explicit owner decision.
- Provide clear permission education, an always-visible running indicator, and a one-action disable path.

Automatic identification of the current Instagram/X/TikTok/Reddit post is **not committed functionality**. The experiment may be rejected if it cannot be implemented reliably and compliantly.

## Phase 7 — Browser extension

Goal: send the active page or explicitly selected media URL to the backend.

- Select Manifest V3 targets and supported browsers.
- Prefer toolbar/context-menu actions before page overlays.
- Request minimal optional host permissions and validate all messages.
- Add per-browser packaging, automated checks, privacy disclosure, and store-review documentation.

Direct in-page buttons are progressive enhancement, not a guaranteed cross-site contract; DOM structures change frequently.

## Phase 8 — Operations and optional scaling

Goal: make deliberate production choices based on observed use.

- Add authentication, per-user authorization, quotas, rate limiting, audit events, and abuse prevention before any public deployment.
- Add PostgreSQL/object storage/separate workers/a broker only if multi-user load or horizontal scaling demands them.
- Add update automation with pinned versions, staged rollout, dependency scanning, SBOM, and signed release artifacts.
- Evaluate WhatsApp sticker conversion as an independent media-processing feature with explicit size, duration, codec, and privacy constraints.

## MVP acceptance criteria

The MVP is accepted only when all applicable criteria below are demonstrated in a supported local/self-hosted environment.

### Setup and diagnostics

- A clean checkout can be restored, built, tested, and started using documented commands and pinned dependencies.
- Startup fails fast with an actionable health error when yt-dlp, FFmpeg, storage, or the database is unavailable or incompatible.
- Native and Docker setups report application, yt-dlp, and FFmpeg versions without exposing secrets.

### URL analysis

- Given a supported, publicly reachable, authorized test URL, the API returns title, source platform/extractor, duration when known, thumbnail reference, and normalized selectable formats.
- Only `http` and `https` URLs are accepted; embedded credentials, unsupported ports/schemes, loopback, private, link-local, multicast, reserved, and cloud-metadata destinations are rejected.
- Every redirect is revalidated, DNS rebinding defenses are exercised, and the same outbound policy applies to child processes.
- Unsupported, removed, login-required, rate-limited, and malformed URLs return stable Problem Details codes with safe user messages.
- Platform compatibility is described as best effort; changing third-party websites cannot make a release test nondeterministic.

### Downloads and conversion

- A user can choose one approved video preset or MP3 preset and create exactly one job.
- No request field is interpreted as a shell fragment or arbitrary yt-dlp/FFmpeg option.
- The job moves only through documented states: `Queued`, `Analyzing`, `Downloading`, `Processing`, `Completed`, `Failed`, or `Cancelled` (exact transition names may be refined by ADR).
- Progress is observable through SignalR and a normal status endpoint; reconnecting does not lose the authoritative state.
- Cancellation and timeout terminate the complete child-process tree and leave no finalized partial output.
- File names cannot escape the configured output directory and are safe for supported filesystems and HTTP headers.
- Completed output matches the selected media type and is downloadable through an authorization-aware application endpoint.

### Reliability and resource control

- Configured concurrent-job, queue-length, maximum-output-size, maximum-duration, process-timeout, and disk-space limits are enforced and tested.
- A restart produces deterministic recovery for queued/running jobs and never silently reports an incomplete file as complete.
- Temporary files are removed after completion, failure, cancellation, timeout, and configured expiration; cleanup is idempotent.
- Duplicate client retries can use an idempotency mechanism to avoid accidentally creating duplicate jobs.

### History and web experience

- The web UI supports URL submission, metadata preview, preset selection, progress, cancellation, result retrieval, and a paged local history.
- Empty, loading, reconnecting, success, failure, timeout, and cancellation states are accessible by keyboard and understandable without color alone.
- History contains status and nonsensitive metadata; secrets, cookies, authorization headers, and signed URLs are never displayed or persisted in logs.
- The user sees an explicit authorization/responsibility notice before starting a download.

### Security and quality

- Unit and integration suites pass; an end-to-end test uses controlled media rather than depending solely on a live social network.
- Structured logs correlate analysis/download activity by job ID and redact sensitive values.
- API request-size limits, rate limiting, security headers, and safe error handling are enabled.
- The application has no DRM-bypass or access-control-bypass path and does not accept browser cookies in the MVP.
- Dependency/license inventory and redistribution notices are included in release artifacts.
- A basic threat model covers SSRF, command injection, path traversal, malicious media, denial of service, secret leakage, and public-proxy abuse.

## Explicit non-goals for MVP

- Guaranteed support for every Instagram, X, TikTok, or Reddit URL.
- Private/authenticated content or cookie import.
- DRM-protected content.
- Playlists, bulk jobs, scheduling, or arbitrary yt-dlp commands.
- Android, overlay, automatic current-post detection, or browser extension.
- Multi-user SaaS, horizontal scaling, or cloud object storage.
- WhatsApp sticker creation.

