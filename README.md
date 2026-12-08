# UniversalVideoDownloader

UniversalVideoDownloader is a planned cross-platform application for downloading videos, audio, images, GIFs, and carousel media when the user has permission to download the content.

> **Status:** Phase 1 is complete locally. Phase 2 has a verified but non-durable asynchronous video-download flow. A first usable Phase 3 web slice now exposes analysis and video download through Blazor. Jobs are currently in memory and are lost on restart; production child-process network isolation remains a release gate.

## Intended products

- ASP.NET Core Web API for metadata analysis, download orchestration, history, and file delivery.
- Blazor web client for submitting URLs, selecting formats, and monitoring jobs.
- .NET MAUI Android client, initially focused on the Android share menu and job monitoring.
- Browser extension, after the web MVP, for explicitly sending the current page URL to the application.

The project will not bypass DRM, paywalls, authentication, access controls, or other technical protection measures. Users are responsible for having permission and complying with applicable laws and platform terms.

## MVP

The first usable release is a **single-user, self-hosted web application**. Its scope is deliberately smaller than the long-term vision:

- Accept one public `http` or `https` media URL at a time.
- Analyze the URL through yt-dlp and return normalized metadata and available choices.
- Download the selected video or extract audio as MP3.
- Show queued, running, completed, failed, and cancelled states in real time.
- Allow cancellation and retrieval of completed files.
- Keep a local download history and clean expired temporary/output files according to configuration.
- Run locally with pinned yt-dlp and FFmpeg dependencies, with a Docker deployment documented after the native development flow works.

Images, GIFs, carousels, Android, overlays, browser extensions, playlists, authentication for private content, and WhatsApp stickers are outside the first MVP unless promoted through an explicit roadmap decision.

## Proposed architecture

Use a modular monolith with a durable job record and a bounded in-process worker queue. This keeps the first deployment simple while leaving seams for a separate worker or broker if real load later requires them.

```text
Web / Android / Browser Extension
                |
          HTTP API + SignalR
                |
       Application use cases
          /             \
  Domain policies     Infrastructure
                     /      |       \
                 yt-dlp   FFmpeg   SQLite/files
```

Proposed solution layout:

```text
UniversalVideoDownloader.slnx
global.json
Directory.Build.props
Directory.Packages.props
src/
  UniversalVideoDownloader.Domain/
  UniversalVideoDownloader.Application/
  UniversalVideoDownloader.Contracts/
  UniversalVideoDownloader.Infrastructure/
  UniversalVideoDownloader.Api/
  UniversalVideoDownloader.Web/
  UniversalVideoDownloader.Android/       # created only in the Android phase
tests/
  UniversalVideoDownloader.UnitTests/
  UniversalVideoDownloader.IntegrationTests/
  UniversalVideoDownloader.ArchitectureTests/
browser-extension/                         # created only in the extension phase
deploy/
  docker/
docs/
  adr/
  security/
```

Project responsibilities:

- `Domain`: job states, media/format value objects, invariants, and policies with no infrastructure dependencies.
- `Application`: analyze, enqueue, cancel, query history, clean up, and obtain result use cases; ports for processes, storage, clock, and event publication.
- `Contracts`: versioned HTTP/SignalR request and response contracts only; no EF entities or domain objects exposed directly.
- `Infrastructure`: yt-dlp/FFmpeg adapters, SQLite persistence, file storage, URL safety checks, process supervision, and cleanup.
- `Api`: composition root, HTTP endpoints, SignalR hub, rate limiting, health checks, and hosted workers.
- `Web`: Blazor UI consuming public API contracts; it does not access the database or process adapters.

## Key technical choices to validate

| Area | Initial decision | Reason |
|---|---|---|
| Runtime | [.NET 10 LTS](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) | Requested baseline and active LTS; pin with `global.json` and stay current on servicing patches. |
| Architecture | Modular monolith | Clear boundaries without operational overhead from microservices. |
| Persistence | SQLite via EF Core | Appropriate for a single-node, single-user MVP; migrations and provider replacement remain possible. |
| Queue | Durable DB state plus bounded `Channel<T>` wake-up queue | Backpressure and restart recovery without adding Redis/RabbitMQ. The database is authoritative; the channel is not. |
| Processing | Supervised child processes | Keeps yt-dlp and FFmpeg replaceable and limits command-injection risk. |
| Progress | SignalR plus HTTP status fallback | Responsive UI without making correctness depend on a live connection. |
| Web UI | Blazor consuming the API | Ensures Android and extension use the same public application boundary. |
| Android | Thin MAUI client first | Avoids bundling Python, JavaScript runtimes, yt-dlp, and FFmpeg before offline processing is justified. |
| Deployment | Native local development, then Docker | Faster debugging first; reproducible self-hosting afterward. |

## Development environment status (2026-12-04)

The Windows workspace has the foundation needed to build the proposed solution:

| Dependency | Observed state |
|---|---|
| Workspace | `C:\Users\igorg\Downloads\UniversalVideoDownloader` is an independent Git repository. Work must remain inside this repository. |
| .NET | SDK 10.0.404 is installed and pinned by `global.json`; .NET 8 remains available side by side for unrelated projects. |
| Git | 2.52.0 available. |
| VS Code | 1.143.0 x64 available; only a Tizen C# extension was detected among relevant extensions. |
| Python | Miniconda Python 3.14.6 exists outside `PATH`. A standalone yt-dlp binary is preferable for the server build. |
| Docker | Not found in `PATH`. |
| yt-dlp | Version 2026.11.23 is provisioned under the Git-ignored `.tools/` directory with SHA-256 verification; it is intentionally not added to global `PATH`. |
| FFmpeg/ffprobe | LGPL Windows x64 build `n9.1-10-g918444b930` is provisioned under `.tools/` with SHA-256 verification; it is intentionally not added to global `PATH`. |
| Node.js/npm | Not found in `PATH`; needed later for a TypeScript browser extension. |
| Java/Android SDK/ADB | Not found in `PATH`; needed for MAUI Android development. |
| Package manager | `winget` and Chocolatey were not found in `PATH`. |

Hardware, Windows version, free disk space, and virtualization support could not be read because the restricted environment denied system queries. They must be checked before installing Android emulators or Docker.

Remaining environment preparation:

1. Open `UniversalVideoDownloader/` itself as the IDE workspace so Git and project-relative tooling use the correct root.
2. Install the C# Dev Kit/.NET tooling for VS Code, or a supported Visual Studio installation.
3. Install Docker Desktop only for the container milestone and confirm virtualization/resources first.
4. Install the MAUI workload, JDK, Android SDK, and ADB only when the Android phase begins.
5. Install a current Node.js LTS release only when the browser-extension phase begins.

## Build and test

From the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./eng/provision-tools.ps1
dotnet restore UniversalVideoDownloader.slnx
dotnet build UniversalVideoDownloader.slnx --no-restore
dotnet test UniversalVideoDownloader.slnx --no-build
```

The SDK is pinned to 10.0.404 with latest-patch roll-forward inside that feature band. Package versions are managed centrally in `Directory.Packages.props`.

During development, the API exposes `GET /health/tools` on its configured loopback address. It reports availability and version for yt-dlp, FFmpeg, and ffprobe without exposing their filesystem paths.

The current Phase 1 endpoint is `POST /api/v1/media/analyze`:

```json
{
  "url": "https://www.reddit.com/r/videos/comments/example"
}
```

It accepts allowlisted Instagram, X/Twitter, TikTok, and Reddit hosts, returns metadata only, rejects playlists/collections, and does not accept cookies or raw yt-dlp options. The endpoint is rate-limited to 10 requests per minute per remote address. Use only public content that you are authorized to access.

The initial Phase 2 API accepts only the server-owned `video` preset:

```http
POST /api/v1/downloads
Content-Type: application/json

{
  "url": "https://supported.example/authorized-post",
  "preset": "video"
}
```

Use `GET /api/v1/downloads/{id}` for status, `POST /api/v1/downloads/{id}/cancel` for cancellation, and `GET /api/v1/downloads/{id}/result` after completion. This is not yet a durable MVP: jobs are in memory and progress percentages, restart recovery, MP3, and retention cleanup remain pending.

### Run the first web interface

Provision the tools once, then open two PowerShell terminals in the repository root. Start the API in the first terminal:

```powershell
dotnet run --project src/UniversalVideoDownloader.Api --launch-profile http
```

Start the Blazor client in the second terminal:

```powershell
dotnet run --project src/UniversalVideoDownloader.Web --launch-profile http
```

Open `http://localhost:5253`, paste a supported public URL that you are authorized to download, select **Analisar link**, confirm the authorization notice, and select **Baixar vídeo**. Keep both terminals open while using the interface. The API address is configured in `src/UniversalVideoDownloader.Web/wwwroot/appsettings.json` and local CORS is restricted to the documented web-client origins.

This anticipated Phase 3 slice currently supports the fixed `video` preset and HTTP polling. It does not yet provide MP3, format selection, percentage progress, durable history, or SignalR updates.

## Documentation

- [PROJECT_CONTEXT.md](PROJECT_CONTEXT.md): constraints, feasibility, risks, architecture rationale, and open decisions.
- [ROADMAP.md](ROADMAP.md): incremental delivery plan and MVP acceptance criteria.
- [AGENTS.md](AGENTS.md): working rules for development agents and contributors.
- [docs/security/phase-1-threat-model.md](docs/security/phase-1-threat-model.md): implemented URL defenses and the remaining child-process egress gate.
- [docs/testing/live-download-verification.md](docs/testing/live-download-verification.md): reproducible CC0 live-download evidence for the initial Phase 2 flow.

## Reference projects and license posture

The project may learn from the workflows and user experience of [Cobalt](https://github.com/imputnet/cobalt), [MeTube](https://github.com/alexta69/metube), [Seal](https://github.com/JunkFood02/Seal), [YTDLnis](https://github.com/deniscerri/ytdlnis), [Parabolic](https://github.com/NickvisionApps/Parabolic), and [yt-dlp](https://github.com/yt-dlp/yt-dlp). No source has been copied. Cobalt and MeTube use AGPL-family licensing; Seal and YTDLnis use GPLv3; Parabolic uses MIT; yt-dlp source is primarily Unlicense but distributed executables can include GPL components. Every redistributed binary needs a release-time third-party license audit. See `PROJECT_CONTEXT.md` for the detailed reference matrix.

UniversalVideoDownloader source code is licensed under the [MIT License](LICENSE). This does not replace or relax the separate licenses and notices for yt-dlp, FFmpeg, or other dependencies and redistributed binaries.

Pinned development-tool information is recorded in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The binaries themselves are downloaded locally and are not committed.

