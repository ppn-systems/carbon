---
name: carbon-engine-ecs
description: >-
  Rules for simulation, determinism, gameplay config and client rendering. Use
  for work in engine/, graphics/, app/, desktop/ or resources/config/, and for
  desync or world-generation bugs.
---

# Simulation and rendering

Read the gameplay document in `docs/` for a system before you change it.

## Simulation

- The engine has no graphics, network or database code.
- Components are unmanaged structs without behaviour. Per-entity managed state lives in an attachment that resets fully for reuse.
- Never keep an attachment in a field or closure; keep the entity and fetch again.
- Systems hold no per-entity state. Order within a tick is behaviour: choose the phase on purpose and test what depends on it.
- Time is ticks. Never assume the tick rate or read the wall clock.
- A rule the server runs on its tick is a world feature; `carbon-repo-navigation` says how one is added. Its step allocates nothing: delegates are cached and enumerators concrete.
- Mark changed transforms dirty, or they do not replicate.
- One visibility rule decides what players see. Do not add a second.

## Determinism

- Client and server derive terrain and movement from the same code and public seed. Update golden values only for an intended change, and say so in the PR.
- Gameplay outcomes use the server's secret entropy. Each new kind of roll gets its own domain.

## Gameplay data

- Balance numbers live in config, not code. The client reads synced config and never owns a number.
- A new config document has validation, a source-generated JSON type and a README entry.
- Mark rates, odds and prices as server-only. No test catches the omission.
- New ids get text in every locale and art where they are visible.
- When numbers change, regenerate the balance report and update the matching document.

## Rendering

- `graphics/` knows no game terms; game drawing belongs to `app/`.
- Rendering reads interpolated state and never writes simulation state.
- Cache text drawn every frame. No player-facing literals in code.
- Dispose GPU resources with their owner.
- Capture screenshots before and after a visual change, publish them with `tools/screenshots/publish.sh <pr> <files>` and paste the printed links in the PR. Never commit them to the feature branch: deleting them later costs a commit, a CI restart and a red documentation test in between.
