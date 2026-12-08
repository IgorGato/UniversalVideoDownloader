# Phase 1 media-analysis threat model

Status: complete for the local Phase 1 vertical slice as of 2026-12-04; production network isolation remains a release gate.

## Scope

Phase 1 accepts one user-supplied URL and asks yt-dlp for metadata without downloading the media file. The service is local, single-user, self-hosted, and loopback-bound by default. Private/authenticated content, cookies, playlists, arbitrary extractor options, and DRM or access-control bypass are outside scope.

## Implemented controls

- Accept only absolute HTTP or HTTPS URLs with default ports and no embedded credentials.
- Allow only Instagram, X/Twitter, TikTok, and Reddit root domains and their subdomains.
- Resolve the initial host and reject DNS failures, mixed public/non-public answers, loopback, private, link-local, multicast, reserved, documentation, benchmarking, and metadata-service ranges for IPv4 and IPv6.
- Normalize the URL and remove its fragment before it reaches the extractor.
- Select a server-owned yt-dlp extractor set for the classified platform.
- Build process arguments with `ProcessStartInfo.ArgumentList`; never invoke a shell or accept client-provided switches.
- Bound stdout/stderr, enforce a configurable timeout, propagate cancellation, and terminate the process tree.
- Disable playlists and downloads during analysis, limit retries, and reject collection-shaped JSON.
- Return stable Problem Details codes without echoing the submitted source URL.
- Limit the analysis endpoint to 10 requests per minute per remote address.
- Route yt-dlp HTTP and HTTPS connections through a per-operation authenticated loopback proxy.
- Resolve and validate every HTTP or CONNECT destination, permit only ports 80/443, and connect to the validated IP address rather than resolving it a second time.

## Residual high-risk gap

The controlled proxy now validates HTTPS tunnels created by the pinned yt-dlp binary, including redirects, extractor APIs, and media hosts. It also connects to the validated address, reducing DNS rebinding exposure.

The remaining production defense-in-depth item is to run yt-dlp in an isolated worker/container with deny-by-default direct egress, making the proxy the only outbound path.

The pinned yt-dlp binary is expected to honor its server-owned proxy argument during native development. The operating-system/container rule is still required to contain a defective or replaced binary.

## Required exit tests

- Redirect from an allowed public host to loopback, RFC1918, link-local, cloud metadata, and IPv6 ULA destinations is blocked.
- Redirect chains are bounded and each hop is validated.
- Public DNS followed by a non-public resolution cannot reach the destination.
- yt-dlp cannot connect directly around the selected outbound control.
- Timeout and cancellation kill the complete process tree.
- Logs and Problem Details do not disclose source query tokens or extractor stderr.
