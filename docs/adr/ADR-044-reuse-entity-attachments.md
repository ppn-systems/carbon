# ADR-044: Reuse Entity Attachments After Despawn

- **Date**: 2026-11-27
- **Status**: Accepted
- **Resolves**: Audit round 3 ALLOC-11, round 2 PERF-12, round 1 ECS-3
- **Amends**: `carbon-engine-ecs` skill
- **Scope**: `engine/Carbon.Simulation/ECS` (`IReusableAttachment`, `EntityAttachmentStore<T>`), `StatSheet`, `ThreatTable`, `PathWaypointBuffer`, `MonsterFactory`, `tests/`

## Context

Per-entity managed state in `EntityAttachmentStore<T>` was discarded on despawn (`EntityManager` → `IAttachmentStore.RemoveBySlot`), causing monster kill-and-respawn waves to allocate 576 B per respawn (`StatSheet` 408 B + `ThreatTable` 168 B) and ~1,080 B per first path (`PathWaypointBuffer`). Opt-in store reuse reduces steady-state kill/respawn attachment allocations to 0 B.

## Decision

- **D1 — Opt-in reuse (`IReusableAttachment.ResetForReuse`)**: `EntityAttachmentStore<T>` calls `ResetForReuse()` on despawn/`Remove`/replacing `Set`, keeps the instance, and hands it out in `GetOrAdd` before calling the factory. `StatSheet`, `ThreatTable`, and `PathWaypointBuffer` opt in (`MonsterFactory` uses `GetOrAdd`).
- **D2 — Reset equals fresh**: `ResetForReuse()` clears lists (preserving capacity) and zeros arrays. `AttachmentResetCoverageTests` verifies via reflection that every reusable type resets to a fresh instance's state with zero deviations.
- **D3 — No retained references**: Callers must hold `Entity` handles (generation-checked by the store) and never retain attachment references past the immediate call. `AttachmentReuseGuardTests` fails on any field, property, or non-static lambda/local-function capture of a reusable attachment type across `engine`, `server`, `desktop`, `wasm`, and `graphics`.
- **D4, D5 — Bounded & 0 B guards**: Kept + attached instances never exceed peak concurrent entity count. `RespawnAllocationTests` verifies 0 B in both probe windows across full 8-player kill-and-respawn cycles (including pathing golems).
- **D6 — Docs**: `carbon-engine-ecs` documents `EntityAttachmentStore<T>`, `IReusableAttachment`, and the no-holder rule.
