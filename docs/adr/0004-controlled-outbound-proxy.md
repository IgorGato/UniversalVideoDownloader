# ADR-0004: Controlled outbound proxy for media tools

- Status: Accepted
- Date: 2026-12-04

## Context

Initial URL validation does not cover DNS lookups, redirects, API calls, or media-CDN requests performed internally by yt-dlp. A static platform-domain allowlist also cannot describe every legitimate extractor dependency. The application needs to reject non-public destinations at the point where a child process opens each outbound connection.

## Decision

Create an ephemeral HTTP CONNECT proxy for every yt-dlp analysis operation.

- Bind the proxy only to an operating-system-assigned loopback port.
- Generate new random Basic credentials for every session and pass the proxy URI through the server-owned `--proxy` argument.
- Resolve each requested destination inside the proxy.
- Permit only ports 80 and 443.
- Reject a destination if any DNS answer is loopback, private, link-local, multicast, reserved, documentation, carrier-grade NAT, or otherwise non-public.
- Connect to the already validated IP address instead of resolving the hostname again, reducing DNS rebinding exposure.
- Bound proxy headers, connection establishment time, listener backlog, and session lifetime.
- Close the proxy and all active tunnels when extraction completes, fails, times out, or is cancelled.
- Keep the initial platform allowlist as an input policy; the proxy is the broader network safety boundary for extractor APIs and media CDNs.

Production containers must additionally deny direct child-process egress so a defective or replaced binary cannot bypass the proxy. The in-process proxy constrains the pinned cooperative yt-dlp binary but is not an operating-system sandbox.

## Consequences

- Every HTTPS redirect or auxiliary host opens a new validated CONNECT tunnel.
- DNS rebinding between validation and connection is reduced because the proxy connects to the validated address.
- Proxy credentials are short-lived but appear in the child process argument list; logs must never record the full arguments.
- Plain HTTP requests are rewritten from proxy absolute-form to origin-form, authenticated, resolved, and validated under the same destination policy before forwarding.
- Native development gains meaningful SSRF protection, while production still requires network isolation as defense in depth.

## Alternatives considered

- Initial URL validation only: rejected because the extractor performs independent requests.
- Static allowlisting of every CDN/API domain: rejected because those dependencies change and differ by extractor.
- Container-only egress enforcement: retained as a production layer but insufficient for native development and deterministic policy tests.
