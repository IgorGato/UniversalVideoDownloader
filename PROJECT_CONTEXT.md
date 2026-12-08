# Project context

## Product intent

UniversalVideoDownloader is intended to provide a consistent experience for acquiring media that the user is authorized to download. The long-term vision includes web, Android, and browser surfaces, but the first product should prove the secure server-side download pipeline and a web experience.

This document records the planning baseline and observed implementation state as of **2026-12-04**. Features are considered implemented only when explicitly listed below.

## Feasibility summary

| Capability | Feasibility | Planning position |
|---|---|---|
| Public video/audio download through yt-dlp | High, but extractor support changes with websites | MVP, best-effort support with pinned/updatable dependency and controlled presets. |
| Metadata, thumbnails, formats | High for extractors that expose them | MVP; normalize missing/irregular fields. |
| MP3 conversion | High with FFmpeg | MVP; fixed safe presets and resource limits. |
| Images/GIFs/carousels | Medium and platform-dependent | Post-MVP; requires multi-artifact modeling and partial-failure rules. |
| History and real-time progress | High | MVP with SQLite, SignalR, and HTTP fallback. |
| Android share menu | High | First Android milestone; standard user-driven integration. |
| Local yt-dlp/FFmpeg inside Android MAUI | Medium/low complexity-to-value ratio | Deferred. Native packaging, updates, ABI size, Python/JS runtime, process execution, and store distribution need a prototype. |
| Floating Android overlay | Medium for a simple explicit action | Experimental post-MVP; requires special permission and foreground lifecycle handling. |
| Automatic current-post detection in another app | Low/reliability and policy risk | Not committed. Avoid accessibility/screen scraping/clipboard surveillance. Prefer share intent. |
| Browser toolbar/context-menu action | High | Post-MVP. |
| Button injected over every site video | Medium/fragile | Progressive enhancement; site DOM and CSP change and store permissions must stay minimal. |
| WhatsApp sticker conversion | High as isolated FFmpeg processing | Future feature after core reliability; output constraints need separate acceptance criteria. |

## Architectural position

### Modular monolith first

The API, durable job store, worker, and SignalR hub should initially run in one ASP.NET Core host, with the Blazor client as a separate UI boundary. Internal layers remain separable, but deployment stays simple.

Microservices are not justified for a single-user MVP. If measured workloads later require independent scaling, the process worker can be extracted behind the existing application port and durable state model.

### Queue durability without a broker

An in-memory `Channel<T>` provides bounded backpressure and wakes workers, but it cannot be the source of truth. SQLite stores jobs and state transitions. On startup, a recovery service reconciles nonterminal jobs according to an ADR-defined policy. This avoids falsely promising durability from an in-memory queue.

### External tools as untrusted processes

The server should execute pinned yt-dlp and FFmpeg binaries as supervised child processes. Commands are constructed exclusively from typed server-owned presets using `ProcessStartInfo.ArgumentList`. Client-supplied raw switches are forbidden.

Each job receives an isolated working directory. The supervisor bounds standard output/error, runtime, concurrent processes, output size, and process-tree lifetime. Final files move atomically into managed storage after validation.

### Platform support is a capability, not hard-coded business logic

yt-dlp's extractor identity and output should drive capability reporting. A small platform classifier may improve display and policy, but domain behavior must not be a large switch statement tied to four brands. Extractors break when sites change; errors and telemetry need to distinguish unsupported input from temporary extractor breakage.

### Android is initially a client

A thin MAUI client reuses the secure backend, reduces application size, and makes share-intent integration straightforward. Its tradeoff is requiring access to a server and potentially uploading/download-routing user media through that server.

Fully local Android processing would improve privacy/offline use but substantially changes distribution: multiple ABIs, FFmpeg licensing/builds, Python and JavaScript runtime requirements, yt-dlp updates, storage permissions, background execution, and process management. That alternative needs a spike before commitment.

## Security model

### SSRF is the highest architectural risk

A downloader intentionally fetches user-selected URLs, so simple controller validation is insufficient. yt-dlp and FFmpeg perform their own requests and redirects. The design must combine:

- canonical parsing and scheme/port restrictions;
- DNS resolution and rejection of loopback, private, link-local, multicast, reserved, and metadata-service addresses for IPv4 and IPv6;
- redirect-by-redirect revalidation and DNS rebinding mitigation;
- container/host egress rules or a controlled outbound proxy so child processes cannot bypass policy;
- request, bandwidth, file-size, duration, disk, process, and concurrency limits;
- local-only default binding and protection against becoming an open public download proxy.

This should be proven in the first vertical slice, not added near release.

### Other principal threats

- Command injection through URLs, output templates, metadata, or format selectors.
- Path traversal and unsafe `Content-Disposition` values through media titles.
- Malicious or malformed media exploiting native codecs or exhausting CPU/memory/disk.
- Secrets leaking through command-line inspection, logs, history, SignalR events, or diagnostics.
- Cross-user file access if authentication is later introduced.
- Queue flooding and unbounded extractor output.
- Stale/partial files being served as complete after crashes.

Required mitigations and test expectations are in `AGENTS.md` and `ROADMAP.md`.

## Reference projects

The following are references for concepts and UX, not dependencies by default.

| Project | Useful lessons | License posture and constraint |
|---|---|---|
| [Cobalt](https://github.com/imputnet/cobalt) | Minimal URL-first UX, normalized API, privacy-minded product framing, constrained options | Core/API is AGPL-3.0. Study behavior; do not copy code unless this project deliberately adopts compatible AGPL obligations. Package licenses may differ and must be checked individually. |
| [MeTube](https://github.com/alexta69/metube) | Self-hosted queue/history model, WebSocket-style progress, Docker operations, configurable presets | AGPL-3.0. Ideas are usable; copied/derived code would impose copyleft obligations. Free-form yt-dlp options shown by such tools are intentionally excluded from this MVP. |
| [Seal](https://github.com/JunkFood02/Seal) | Strong Android UX, Material design, download management, embedded mobile toolchain lessons | GPL-3.0 plus branding restrictions described by the project. Do not copy code, name, assets, or branding into a differently licensed app. |
| [YTDLnis](https://github.com/deniscerri/ytdlnis) | Share-target UX, queue/history, package updates, advanced Android workflows | GPL-3.0 plus branding restrictions described by the project. Its breadth demonstrates feasibility but also why this project's MVP should remain narrow. |
| [Parabolic](https://github.com/NickvisionApps/Parabolic) | C#/.NET process orchestration, shared core across native frontends, concurrency, browser-extension UX | MIT for project code, subject to file/dependency notices. It is the most license-permissive code reference, but attribution and dependency review still apply. |
| [yt-dlp](https://github.com/yt-dlp/yt-dlp) | Extraction engine, JSON metadata, format selection, progress, post-processing integration | Repository/PyPI source is primarily Unlicense; standalone/bundled releases include components under other licenses, notably GPLv3+ in some executables. Audit the exact artifact and `THIRD_PARTY_LICENSES` before redistribution. |

FFmpeg licensing depends on how a selected binary is configured and which optional components it contains; it may be LGPL or GPL. The project must record the exact build and comply with its notices/source or relinking obligations as applicable. Legal review may be appropriate before public distribution.

No reference source code has been copied during planning.

## Decisions challenged

### “Multiplatform” does not mean all clients should execute downloads

Centralizing extraction and conversion in the backend is the lower-risk first design. Blazor, Android, and the extension become clients. If private/offline Android processing becomes a core requirement, it should be treated as a second execution architecture rather than assumed reuse from the server.

### Overlay should not be the primary Android interaction

Android's share target is reliable, explicit, and aligned with user intent. A floating overlay can display an action, but it cannot reliably know another app's current post URL. Accessibility inspection, screen capture/OCR, clipboard polling, or undocumented deep integration adds privacy, policy, accessibility, maintenance, and OEM risks. The roadmap therefore validates sharing first and makes overlay a rejectable experiment.

### SignalR carries observations, not truth

Clients can disconnect. Job status is persisted and queryable over HTTP; SignalR only reduces latency for progress updates. This prevents UI reconnection from affecting correctness.

### Docker is a delivery target, not the primary inner loop

Native tool execution and fake-process integration tests should work first. Docker is then used to pin production dependencies and permissions. This makes process debugging easier while avoiding two divergent setups.

### Avoid guaranteeing named social platforms

Instagram, X, TikTok, and Reddit actively change markup, APIs, authentication, and anti-bot systems. The product can prioritize and monitor them, but acceptance tests should describe supported public content classes and controlled fixtures rather than promise every URL on each brand.

## Data and lifecycle draft

Planned high-level entities:

- `DownloadJob`: ID, normalized source reference, selected preset, state, timestamps, progress snapshot, safe failure code, output reference, expiration, and concurrency/version token.
- `MediaDescriptor`: extractor/source, title, duration, thumbnail reference, media items, and format choices.
- `DownloadPreset`: server-owned typed selection for video or audio; no raw command fragments.
- `StoredArtifact`: internal ID, safe display name, media type, size, checksum when enabled, managed path/key, created time, and expiry.

Do not persist source cookies or authorization headers in the MVP. Decide whether full source URLs can contain sensitive query tokens; default to a redacted display form and minimal encrypted persistence only if recovery requires the full value.

## Observed development environment

Inspection was performed from `C:\Users\igorg\Downloads\RetroArchImport\RetroArch` on 2026-12-04.

The standalone repository was relocated to `C:\Users\igorg\Downloads\UniversalVideoDownloader` on 2026-12-07. The original observations below are retained as environment history.

- The folder is an unrelated Tizen web project named RetroArch, with existing JavaScript, HTML, assets, a built `.wgt`, and no Git metadata.
- No parent/workspace `AGENTS.md` was found.
- `rg` is unavailable, so PowerShell enumeration was used as fallback.
- .NET host/runtime 6.0.11 x64 is installed, but no SDK or workload is installed; `dotnet workload list` cannot operate without an SDK.
- Git 2.52.0 and VS Code 1.143.0 x64 are available.
- Miniconda Python 3.14.6 exists at `C:\Users\igorg\miniconda3\python.exe` but is not on `PATH`.
- Docker, Docker Compose, Node.js, npm, Java, ADB, `winget`, and Chocolatey were not discoverable on `PATH`.
- yt-dlp 2026.11.23 and FFmpeg/ffprobe `n9.1-10-g918444b930` were subsequently provisioned inside the Git-ignored `.tools/` directory with verified SHA-256 hashes. They are intentionally not placed on global `PATH`.
- Relevant detected VS Code extension: `tizen.vscode-tizen-csharp`; MAUI/.NET/Docker extensions were not detected by the filtered check.
- Restricted permissions prevented reliable OS, CPU, memory, virtualization, and disk-capacity inspection.

The .NET 10.0.404 SDK and 10.0.15 runtimes were installed on 2026-12-04. The repository contains a nine-project solution. The current Release build completes with zero warnings and zero errors, and all 89 automated tests pass. A loopback smoke test confirmed the API foundation and successful diagnostics for yt-dlp, FFmpeg, and ffprobe.

Phase 2 now has a verified initial non-durable video flow: a guarded job aggregate, bounded in-memory queue, background workers, a server-owned video preset, supervised yt-dlp execution, isolated GUID-based output directories, cancellation, safe status/result endpoints, and size/timeout limits. A 127 KB CC0 Wikimedia fixture completed through the API and was validated as MP4 with ffprobe. SQLite persistence, restart recovery, progress reporting, MP3, and expiry cleanup remain.

The first Phase 3 slice was deliberately anticipated before Phase 2 completion so the existing vertical flow can be exercised without manual HTTP commands. The Blazor WebAssembly client supports URL analysis, metadata preview, authorization confirmation, creation and cancellation of a video job, HTTP polling of authoritative job state, user-facing errors, and completed-file retrieval. It remains a development preview: it has no durable history, selectable formats, MP3, percentage progress, SignalR transport, or container deployment.

Phase 1 implements strict initial URL validation for allowlisted Instagram, X/Twitter, TikTok, and Reddit hosts; DNS and non-public IP rejection; bounded and cancellable child-process execution; an authenticated per-operation proxy that validates yt-dlp HTTP and HTTPS destinations; yt-dlp JSON metadata parsing; and `POST /api/v1/media/analyze` with rate limiting and safe Problem Details responses. It does not download media. Deny-by-default direct egress remains a production-container release gate.

## Open decisions

Resolved foundation decisions:

- This `UniversalVideoDownloader` directory is an independent Git repository located directly under `C:\Users\igorg\Downloads`; all tooling and edits must use this directory as the root.
- The MVP is local, single-user, self-hosted, and loopback-bound by default. Public internet exposure is not supported.
- Project source is MIT-licensed; every redistributed tool retains its own obligations and notices.
- Android starts as a thin backend client. Fully local Android processing requires a later spike and ADR.
- Initial host matrix: Windows development and a Linux x64 production container. Additional native hosts are best effort until explicitly added.
- Initial configurable limits: two concurrent jobs, queue depth 20, 2 GiB output, two-hour media duration, 90-minute job timeout, 24-hour retention, and 5 GiB minimum free disk.

Phase 0 has no remaining MVP blocker. Linux container artifacts still require a separate audit when the Docker phase starts.

Important but nonblocking until later phases:

1. Is Google Play distribution required? This materially affects overlay, executable update, and bundled tool decisions.
2. Which browsers and stores are required for the extension?
3. Should authenticated/private media ever be supported? If yes, credential isolation and retention need a separate threat model.

## Completed foundation increment

1. Initialize the dedicated repository and scaffold the empty solution/projects.
2. Add build defaults, central packages, formatting, baseline tests, and CI.
3. Write ADR-0001 (modular monolith), ADR-0002 (supervised process adapter), and ADR-0003 (URL/egress security boundary).
4. Implement only startup dependency diagnostics and a fake process adapter.
5. Build and run all tests before beginning live yt-dlp metadata extraction.

These foundation tasks and the local Phase 1 media-analysis slice are complete. Work is now proceeding through the Phase 2 download engine described in `ROADMAP.md`.

