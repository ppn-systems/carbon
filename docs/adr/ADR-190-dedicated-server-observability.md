# ADR-190: Dedicated server observability

- **Date**: 2026-12-27
- **Status**: Accepted
- **Scope**: `server/Carbon.Host`, `library`, `deploy`, `tools/ci`

## Context

Operators running a dedicated server need live subsystem telemetry (process CPU, GC, allocations, buffer pools, connections, packet dispatch, rate limiters) and bounded multi-day metric history (`n12d` dashboard protocol) without deploying external agents or exposing gameplay/player data. The AOT-compatible `Nalix.Observability` and `Nalix.Observability.Contracts` (`14.4.6`, `net10.0`) packages are consumed via NuGet (`Directory.Packages.props`).

## Decision

- **D1 — Dedicated server only.** `Carbon.Host` references `Nalix.Observability` and `Nalix.Observability.Contracts` via NuGet (`Directory.Packages.props`). `Startup.Build` registers `.UseObservability(...)` only when `NetworkEndpoint.Observability` is provided (`launch.Singleplayer is null` in `NetworkStep.Build`). Local singleplayer worlds spawned by `Carbon.Desktop` (`launch.Singleplayer is not null`) do not map the observability handlers (`0x00FF` `ObservabilityAccess`, `0x00FE` `RuntimeObservation`), generate no key file, and run no background history recorder.
- **D2 — Key, history storage, and container image.** On a dedicated server, the 32-byte admin key is loaded from (or generated at) `ObservabilityKey.DefaultPath` (`observability.private` under Nalix's configuration directory) and daily `.nxh` metric history is written to `observability-history` under Nalix's data directory (both under `/data` in the Docker image). Presenting the key grants only `PermissionLevel.OBSERVER`, which answers `RuntimeObservation` (`StrictMatch`) and grants no gameplay or operator command permission. `deploy/Dockerfile.host` copies `library/` into the build stage, and `tools/ci/scope.py` includes `library/*` in `IMAGE_PATHS`.

## Alternatives considered

- **Enabling observability on local singleplayer worlds too:** rejected because singleplayer hosts have no external operator and should not write recurring `.nxh` history files every 10 seconds on a player's desktop.

## Consequences

- Dedicated servers expose encrypted `0x00FF` / `0x00FE` observability endpoints gated by `observability.private` and retain 7 days of `.nxh` metric history by default.
- Local worlds and default `TestHostNetwork` instances leave observability off unless `ObservabilityPaths` is explicitly supplied.
