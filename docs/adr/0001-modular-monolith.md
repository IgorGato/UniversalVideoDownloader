# ADR-0001: Modular monolith for the MVP

- Status: Accepted
- Date: 2026-12-04

## Context

The product needs an HTTP API, background media processing, durable job state, real-time progress, a web client, and later Android and browser clients. The first release is a single-user, self-hosted application. There is no measured load or organizational boundary that justifies independently deployed services.

## Decision

Build the MVP as a modular monolith:

- `Domain` owns business invariants and has no project-layer dependencies.
- `Application` owns use cases and ports and depends only on `Domain`.
- `Contracts` owns public transport contracts and has no project-layer dependencies.
- `Infrastructure` implements application ports and depends on `Application` and `Domain`.
- `Api` is the server composition root and may depend on `Application`, `Contracts`, and `Infrastructure`.
- `Web` consumes public contracts and the HTTP/SignalR API; it does not access persistence or process adapters.

The API, job worker, SignalR hub, and SQLite store initially run in one server deployment. Architecture tests enforce the principal compile-time boundaries.

## Consequences

- Local development and deployment remain simple.
- Modules can be tested independently without creating distributed-system failure modes.
- A process worker can be extracted later behind application ports if measured load requires it.
- In-process boundaries do not provide security isolation; yt-dlp and FFmpeg require separate process and operating-system controls.

## Alternatives considered

- Microservices: rejected for the MVP because they add network, deployment, observability, consistency, and broker complexity without demonstrated value.
- Single undifferentiated web project: rejected because it would couple domain rules to ASP.NET Core, persistence, and external tools.

