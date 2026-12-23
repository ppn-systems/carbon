---
name: carbon-repo-navigation
description: >-
  Where things are in Carbon and where new code belongs: how to follow one
  feature from packet to handler, world, engine rule, client session and UI,
  where persistence, config, localization and tools live, and how to choose
  the project for a new type. Use when locating code, when unsure which layer
  or project should own something, or when starting work in an unfamiliar
  area.
---

# Finding your way

`AGENTS.md` has the folder map and layer rules, `ARCHITECTURE.md` the module overview, `docs/README.md` the index of gameplay documents. When they disagree with the code, the code is right.

## Follow a feature

Search for the opcode constant or the packet type; it links the whole chain.

| Step | Place |
| :--- | :--- |
| Packet, opcode | `contracts/Carbon.Contracts.<Module>/C2S/`, `S2C/`, `<Module>OpCode.cs` |
| Handler | `server/Carbon.Handlers/<Area>/` |
| Port | `server/Carbon.Abstractions/World/` |
| Command dispatch | `server/Carbon.Application/World/Commands/` |
| World rule | `server/Carbon.Application/World/`: `AuthoritativeWorld.<Area>.cs` partials and the service folders |
| Pure rule or catalog | the domain project in `engine/` |
| Push to clients | `server/Carbon.Host/Networking/WorldOutboundSink.<Area>.cs` |
| Client session | `desktop/Carbon.Desktop.Networking/` |
| Client-facing interface | `desktop/Carbon.Desktop.Abstractions/` |
| Input and interaction | `desktop/Carbon.Desktop/Gameplay/`, `desktop/Carbon.Desktop/Input/`, `desktop/Carbon.Desktop/Scenes/` |
| Panels and HUD | `desktop/Carbon.Desktop.Hud/`, widgets in `desktop/Carbon.Desktop.Ui/` |
| World drawing | `desktop/Carbon.Desktop.Rendering/`, rigs in `desktop/Carbon.Desktop.VectorArt/` |

Chat, social, commands and permissions run outside the world lock, in their own folders of `server/Carbon.Application/`.

## Where does new code go?

- Used by server and client and free of I/O: `engine/`, in the project of its domain. Put it in the lowest project that can own it; the projects form an acyclic graph.
- Seen on the wire: `contracts/`.
- Needs the authoritative state, a player session or the tick: `server/Carbon.Application/World/`.
- Talks to a database: an interface in `server/Carbon.Abstractions/Persistence/`, implementations in `server/Carbon.Infrastructure/Persistence/`.
- Process, configuration, transport: `server/Carbon.Host/`.
- Reusable drawing, audio or windowing without game terms: `graphics/`. Anything that knows an item or a monster: `desktop/`.
- A tuning number: `resources/config/`. Player-visible text: `resources/localization/`.
- Developer tooling: `tools/`, with a README.

`analyzer/` and `wasm/` are empty placeholders. Do not create a project there, or a new top-level folder, without an ADR.

## Persistence: files that change together

SQLite and PostgreSQL are both supported, so a new column or table touches the record and interface in `Carbon.Abstractions`, both schema migrators under a new migration id, shared SQL in `PersistenceStoreSql` or `CharacterStoreSql`, the store for each backend, the in-memory store and the caching decorator when they exist, and `PersistenceStores`. Never edit a migration that is on `master`; add one. Before the first release old development saves may be rejected but must not crash the host (ADR-039).

## History

`docs/adr/` explains why things are as they are. Read the ADRs that a file cites before you change its behaviour. `docs/archive/` is history only; some code comments still point to audit files that now exist only in summary there.
