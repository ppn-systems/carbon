# ADR-067: Replicating Actor Visual Effects and Structure Damage Events

- **Date**: 2026-12-08
- **Status**: Accepted
- **Amended 2026-12-26**: [ADR-169](ADR-169-what-others-see-of-you.md) adds bits 12 and 13 to the mask (D8) and says a quiet entity's row is sent again (D6).
- **Scope**: `contracts/Carbon.Contracts.Entities/` (`ActorVisualEffectMask`, `S2C/EntitySpawn.cs`, `S2C/EntityDeltaBatch.cs`), `contracts/Carbon.Contracts.Maps/S2C/MapStructureChanged.cs`, `contracts/Carbon.Contracts.Common/WireProtocol.cs`, `engine/` (`Carbon.Combat`, `Carbon.Creatures`), `server/` (`Carbon.Abstractions`, `Carbon.Application`, `Carbon.Host`), `desktop/` (`Carbon.Desktop.Abstractions`, `Carbon.Desktop.Networking`, `Carbon.Desktop.Rendering`, `Carbon.Desktop.Audio`, `Carbon.Desktop`), `resources/audio/audio.json`, `tests/`

## Context

Previously, `StatusEffects` packets (`StatusEffectSync`) were only sent to the local owner of an entity, and `MapStructureChanged` carried only `(TileX, TileY, StructureType, DoorState)`. As a result:

1. Remote players and monsters had no client-visible indicator when carrying active status effects (`slimed` root goo, `war_haste` frenzy, `burning`, `poisoned`, `bleeding`, `frostbite`, `stunned`, `slowed`, `iron_aegis`) or the rare per-spawn slime `RareSlimedTrait`, nor could remote `slimed` / `war_haste` transitions trigger spatial audio cues.
2. Monster siege hits on player walls/structures only rewrote the grid without distinguishing damage from placement/repair on `MapStructureChanged`, so clients produced no impact debris or siege-hit sound.

## Decision

- **D1 — Compact status/trait bitmask (`ActorVisualEffectMask`).** Define `[Flags] public enum ActorVisualEffectMask : ushort` in `Carbon.Contracts.Entities` with bits for `Slimed`, `WarHaste`, `RareSlimedTrait`, `Burning`, `Poisoned`, `Bleeding`, `Frostbite`, `Stunned`, `Slowed`, and `IronAegis`.
- **D2 — Entity replication (`EntitySpawn` + `EntityDeltaBatch`).**
  - Append `[SerializeOrder(35)] public ushort VisualEffects { get; set; }` to `EntitySpawn`.
  - Append `[SerializeOrder(11)] public ReadOnlyMemory<ushort> VisualEffects { get; set; }` to `EntityDeltaBatch` (backed by pooled arrays in `DeltaColumns`, so steady-state per-tick broadcasts allocate 0 bytes).
  - Status additions, expirations, clears, and extinguishes recompute `StatusEffectBuffer.ActiveVisualMask` and raise `EntityDirtyMask.Custom` only when the visual mask actually changes.
- **D3 — Structure damage flag (`MapStructureChanged`).** Append `[SerializeOrder(4)] public bool IsDamaged { get; set; }` to `MapStructureChanged`. Only damage mutations (`DamageStructure`, `DamageStructureFromMonster`) set `isDamaged: true`; placements, repairs, door toggles, and deconstruction leave it `false`. Clients emit a structure `PropImpactEvent` when `IsDamaged` is `true`, feeding debris and spatial siege audio.
- **D4 — Client visuals & CC0 audio cues (ADR-057).** `WorldActorRenderer` renders bitwise visual overlays and ground/head particles for local and remote actors with zero heap allocations. `WorldSoundDirector` tracks local and remote `(Slimed | WarHaste)` transitions using fixed pre-allocated scratch arrays and adds three data-driven cues (`status_slimed`, `status_war_haste`, `structure_siege_hit`) backed by existing CC0 mono `.ogg` files.
- **D5 — Wire protocol v22.** `WireProtocol.Version` advances from `21` to `22` (ADR-039).

## Bandwidth

- +2 bytes once on `EntitySpawn`, +2 bytes per dirty entity in `EntityDeltaBatch`, and +1 byte per `MapStructureChanged`. No per-tick dirty flags are raised unless an entity's `ActiveVisualMask` changes.

## Consequences

- Players see `slimed`, `war_haste`, rare slime traits, crowd-control, and DoT visuals on surrounding monsters and allies in real time, and hear spatial status and monster siege cues with zero hot-path allocations.
- Older v21 clients are rejected at authentication so packed fields stay unambiguous.
