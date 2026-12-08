# ADR-0003: URL validation and outbound-network boundary

- Status: Accepted
- Date: 2026-12-04

## Context

The product intentionally retrieves user-selected URLs. Controller-level URL parsing cannot prevent SSRF because DNS answers can change, redirects can cross trust boundaries, and yt-dlp or FFmpeg can issue network requests independently of .NET HTTP clients.

## Decision

Treat URL acceptance and outbound access as a defense-in-depth boundary.

- Accept only absolute `http` and `https` URLs without embedded credentials.
- Restrict ports to an explicit policy.
- Normalize hosts and resolve all addresses before use.
- Reject IPv4 and IPv6 loopback, private, link-local, multicast, unspecified, reserved, documentation, carrier-grade NAT, and cloud-metadata destinations.
- Revalidate every redirect and protect against DNS rebinding.
- Apply equivalent policy to requests made by child processes through a controlled proxy or deployment egress rules; application-only validation is insufficient.
- Bind the MVP to loopback by default and do not support public internet exposure.
- Bound request rate, queue depth, bandwidth, output size, duration, disk use, process time, and concurrent jobs.

The initial configurable defaults are two concurrent jobs, queue depth 20, 2 GiB maximum output, two-hour media duration, 90-minute job timeout, 24-hour artifact retention, and 5 GiB minimum free disk. Tests may override them with smaller values.

## Consequences

- Some unusual but legitimate URLs may be rejected and require an explicit policy change.
- DNS and redirects must be tested with a controlled local test server and resolver abstraction.
- Direct unrestricted process egress is not acceptable for a public deployment.
- Supporting remote multi-user access would require a new threat-model review, authentication, authorization, quotas, and abuse controls.

## Alternatives considered

- URL syntax validation only: rejected because it does not stop SSRF.
- A static domain allowlist: rejected as the only control because supported extractor domains and media CDNs change; it may still be added as an optional restrictive mode.
- Public anonymous service: rejected for the MVP because it would create an open-proxy and resource-abuse risk.

