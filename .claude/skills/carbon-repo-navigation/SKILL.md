---
name: carbon-repo-navigation
description: >-
  Rules for finding code and choosing where new code, data and schema changes
  belong. Use when unsure which layer or project should own something, or
  before a persistence change.
---

# Finding and placing code

- Search for the packet or opcode: it links handler, world, client session and UI.
- When a document disagrees with the code, the code is right. Read the ADRs a file cites before you change its behaviour. Archived documents are history only.

## Where new code goes

- On the wire: `contracts/`.
- Shared by server and client, without I/O: `engine/`, in the lowest project that can own it.
- Needs authoritative state, a session or the tick: the server's application layer.
- Database: an interface in the server's abstractions, implementations in its infrastructure.
- Process, configuration or transport: the host.
- Drawing, audio or windowing without game terms: `graphics/`. Anything that knows an item or monster: `app/`, or `desktop/` for what only the PC has.
- Tuning numbers and player-visible text: `resources/`.
- Developer tooling: `tools/`, with a README.
- No new top-level folder, and no project in a placeholder folder, without an ADR.

## A new world feature

- A class in `World/<Feature>` that takes in its constructor only what it calls.
- In its area under `World/Hosting/Composition` one line that builds it and one property; one property in `WorldFeatures`, one line in `WorldFeaturesAssembly`, and one step in `WorldTickOrder` if it ticks.
- What nothing outside its area reads is a local there, not a property.
- The finished parts and the composition's areas are never handed to a feature: they would become a place to look services up.
- The world itself builds nothing and lends itself to no feature (ADR-130).

## Persistence

- All persistence lives in `server/Carbon.Application/Data/` (`CarbonDatabase`, `Data/Tables/<Domain>/<Entity>.cs`, `Data/Stores/<Domain>/<Entity>Store.cs`).
- There are no migrations (ADR-119). Raise `DatabaseGuard.Version` when changing `[Table]` schemas.
- Do not write code that reads an old format. A directory of another version stops the server and is not changed.
