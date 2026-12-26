# ADR-013: EntityAttackPhase Packet for Server-Authoritative Monster Attack Timelines

- **Date**: 2026-11-26
- **Status**: Accepted
- **Amended by**: [ADR-038](ADR-038-retire-dead-wire-opcodes-and-fields.md) D7 (`ServerTick` and `Interrupted` removed; client resyncs from `Progress`); [ADR-158](ADR-158-a-blow-is-told-before-it-lands.md) D2 (the aim is told again when it locks) and D9 (the monster cast codes are gone)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `tests/`

## Context

Monster attacks previously resolved instantly via `SkillCastBroadcast` with overloaded `AbilitySlot` offsets (`220`/`230`). Data-driven creature attacks (`engine/Carbon.Combat/Attacks`, `docs/gameplay/monsters.md`) run a `Windup -> Travel -> Active -> Recovery` timeline across four kinds (melee, projectile, spell, leap), requiring a dedicated packet for animations and ground telegraphs.

## Decision

- **D1 — Dedicated S2C Packet:** Add `EntityAttackPhase` (`EntityOpCode.EntityAttackPhase = 0x1238`) mirroring `AttackKind`, `AttackPhase`, and `AttackAreaShape`.
- **D2 — Event-Driven Cadence:** Published once per `AttackPhaseChangedEvent` (including `Phase = None`) to the attacker's AoI observers (~60 B/phase); clients advance locally over `PhaseDurationTicks` without per-tick updates.
- **D3 — Server Authority:** Purely presentational; damage still flows exclusively through `CombatHit`, and projectile attacks spawn replicated projectile entities.
- **D4 — Retire Monster `SkillCastBroadcast`:** Monsters stop emitting `SkillCastBroadcast` (legacy `AbilityInputEncoding` helpers remain for older decoders).

## Wire

`EntityAttackPhase` (`0x1238`) `[SerializeOrder]` fields:
- `NetworkId`, `ServerTick` (retired by ADR-038 D7)
- `AttackKind` (`0` melee, `1` projectile, `2` spell, `3` leap)
- `Phase` (`0` none, `1` windup, `2` travel, `3` active, `4` recovery)
- `Shape` (`0` circle, `1` cone), `Interrupted` (retired by ADR-038 D7)
- `TargetX`, `TargetY`, `DirectionX`, `DirectionY`, `AreaRadius`, `HalfAngleRadians`
- `PhaseDurationTicks`, `Progress`
