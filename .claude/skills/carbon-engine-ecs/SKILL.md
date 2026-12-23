---
name: carbon-engine-ecs
description: >-
  Rules for Carbon's simulation and client rendering: ECS components and
  systems, entity attachments, the fixed tick, determinism between server and
  client, spatial queries, data-driven gameplay config, and the boundary to
  graphics and the desktop client. Use when writing or reviewing code in
  engine/, graphics/ or desktop/, when adding a component, system, monster,
  item or config document, and for desync or world-generation bugs.
---

# Simulation and rendering

`engine/` runs on the server and in the client's prediction, without graphics, network or database code. `docs/README.md` lists the document for each gameplay system; read it before changing that system.

## Components and attachments

- A component is an unmanaged struct without behaviour, in `engine/Carbon.Simulation/ECS/Components/` (`EngineDesignTests`). Derived maths goes in a static class beside it, as in `HealthMath`.
- Managed state per entity (stat sheet, threat table, path buffer) lives in an `EntityAttachmentStore<T>`. A type attached on every spawn implements `IReusableAttachment` and resets to the state of a new instance (ADR-044).
- Never keep a reusable attachment in a field or closure; after a despawn it belongs to another entity. Keep the `Entity` handle and fetch again (`AttachmentReuseGuardTests`).

## Systems and the tick

- A system is a static function over pools, like `MovementSystem`, or an `ISimulationSystem` registered on `WorldSimulation` with a `SimulationPhase`. It keeps no per-entity state in fields.
- Order inside a tick is part of behaviour. Choose the phase on purpose and test an interaction that depends on it.
- Iterate spans of a pool with `for`, look up other pools by slot, and mark a changed transform dirty so that it replicates. No allocation and no LINQ (`performance-aot`).
- Time is ticks. Convert seconds from config with the tick rate; never assume 30 Hz and never read the wall clock.
- Query neighbours with `SpatialHashGrid2D` through the span-based methods. A full span keeps the nearest results, so size it for the crowd you expect.
- What a player sees is decided by `SpatialAoiTracker` in the server, with an exit margin against flicker. Do not add a second visibility rule.

## Determinism

- The client regenerates terrain from the public seed and predicts movement with the engine's code. A change in `Carbon.Maps` generation, `Carbon.Physics` or movement changes both sides together; update the golden values in the tests only when the new output is intended, and say so in the PR.
- World generation takes the public seed. Every gameplay outcome (loot, crit, forge, spawns) takes the server's secret key through a `GameplayDomain` (ADR-026). A new kind of roll gets its own domain.

## Gameplay data

Balance lives in `resources/config/`, not in code. Adding a document or a field touches these together:

1. the JSON file, and its line in `resources/config/README.md` for a new document;
2. the `*Document` type, its table or catalog with validation, and the project's `JsonSerializerContext`;
3. loading and hot reload in `ServerGameConfig`; `Program.ServerOnlyDocuments` when clients must not see it (rates, odds, prices);
4. the synced view under `desktop/Carbon.Desktop.Abstractions/Configuration/Synced/` when the client shows it;
5. `DefaultMergeKeyPolicy` when mods may extend it;
6. both locale files for new ids (`resources/localization/README.md`), and vector art for new items or actors;
7. the regenerated report in `docs/balance/` when numbers change (command in `docs/balance/README.md`), and the matching document in `docs/`.

The client never owns a gameplay number: it reads synced config (`ServerAuthorityTests`).

## Rendering

- `graphics/` is generic: windowing, OpenGL, batching, fonts, scenes, audio. Game-specific drawing is in `desktop/Carbon.Desktop.Rendering`, `Carbon.Desktop.Hud` and `Carbon.Desktop.Ui`.
- Rendering reads interpolated state and never writes simulation state.
- Per-frame code obeys the hot-path rules. Text drawn every frame uses `CachedText` or `DerivedTextCache`; no player-facing literal in UI code (`LocalizationLiteralTests`).
- Draw through `SpriteBatch` or `GeometryBatch`, and dispose GPU resources with their owner.
- Check a visual change with `tools/screenshots/capture.sh` before and after. `docs/art/` holds the art rules.
