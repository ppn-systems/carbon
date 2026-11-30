# ADR-029: Server-Authoritative Status Effects

- **Date**: 2026-11-27
- **Status**: Accepted
- **Scope**: `engine/Carbon.Combat/Statuses`, `engine/Carbon.Primitives/Random`, `resources/config/status_effects.json`, `contracts/Carbon.Contracts.Items`, `server/`, `desktop/`, `resources/localization`, `tests/`
- **Builds on**: [ADR-014](ADR-014-server-authoritative-config.md), [ADR-015](ADR-015-survival-needs-persistence.md), [ADR-017](ADR-017-tick-queued-world-commands.md), [ADR-018](ADR-018-rest-need-sleep-and-sit.md), [ADR-026](ADR-026-server-secret-gameplay-entropy.md), [ADR-005](ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)

## Context

Previously, `StatusEffectBuffer` and `StatusEffectSystem` existed as unused engine scaffolds with hardcoded 0.5 slow speed and no definitions, replication, or server registration, while food poisoning was tracked separately in `NeedsComponent`. Monsters could not inflict secondary effects, and no buffs or top-right status UI existed. This ADR establishes data-driven, server-authoritative status effects with config-driven stacking, monster procs, persistence, and owner replication.

## Decision

- **D1, D2 — Definitions (`resources/config/status_effects.json`)**: Synced, hot-reloadable ADR-014 config validated by `StatusEffectCatalog` and `ServerGameData`. Holds effect definitions (`id`, `key`, `icon`, `category`, optional `derived`, `durationSeconds`, `stacking`, `maxStacks`, `tickIntervalSeconds`, `magnitude`, `lethal`, `moveSpeedMultiplier`, `stun`, `healthRegenMultiplier`, `staminaRegenMultiplier`, `persist`), `heavyHit`, `restedOnWake`, and `monsterProcs`. Shipped effects:
  - Debuffs: `poisoned` (Stack ×3, 10 s, 1 dmg/2 s/stack, non-lethal, persisted), `slowed` (Strongest, 3 s, ×0.6 move speed), `bleeding` (Stack ×5, 6 s, 0.75 dmg/1 s/stack, lethal, persisted), `stunned` (Refresh, 0.5 s, no move/attack).
  - Derived: `hungry` (stacks 1–2), `starving`, `tired` (stacks 1–3), `well_fed` (buff, HP regen ×1.5).
  - Buff: `rested` (Refresh, 600 s on wake with rest ≥ 95%, stamina regen ×1.25, persisted).
- **D3 — Stacking (`StatusEffectBuffer.Apply`)**: `Refresh` (1 stack, reset duration/magnitude), `Stack` (up to `maxStacks`, max duration, preserve pulse timer), `Strongest` (replace if `magnitude + (1 − moveSpeedMultiplier)` is strictly greater; extend if equal). Structural changes bump `StatusEffectBuffer.Version`; pulses do not.
- **D4, D5 — Tick & Gameplay**: Each player has a fixed-capacity (8) unmanaged `StatusEffectBuffer` ticked in the ADR-017 world tick with zero steady-state allocations. Effect values are copied on apply so hot reloads do not alter active instances. Move speed multiplies active `moveSpeedMultiplier`s (`stun` forces 0 and drops attacks); lethal pulses route through normal death (clearing all effects); non-lethal pulses stop at 1 HP.
- **D6 — Food poison unified**: `MealCompletedEvent.Poisoned` applies `poisoned` (source `Food`, duration `needs.poisonDurationSeconds`). Each tick mirrors remaining `poisoned` seconds into `NeedsComponent.PoisonRemainingSeconds`.
- **D7 — Monster procs & heavy hits**: Un-dodged monster hits apply `heavyHit.effect` when mitigated damage ≥ `minDamageFraction` of max HP, and roll `monsterProcs` via `StatusProcRoll.Sample` on `GameplayDomain.StatusProc` (ADR-026). Shipped procs: `wild_slime`/`slime_king` slow, `frost_wolf` bleed+slow, `ash_wraith` poison, `orc_warlord`/`crimson_demon` bleed.
- **D10, D11 — Client & scope**: Desktop renders a top-right status strip (`.cvg.json` icons, `[status_effects]` localization, duration ring, click details panel) and hit/poison/slow feedback. Monster target effects are deferred.

## Wire & Persistence

- **D8 — Persistence**: Migration `0010_character_status_effects` (SQLite & PostgreSQL) adds `status_effects TEXT NOT NULL DEFAULT ''` (`CharacterRecord.StatusEffects`). Persists `persist: true` effects as `key:remainingMs:stacks;` (migrating legacy `needs_poison_seconds > 0` to `poisoned` if empty).
- **D9 — Wire (`0x4058–0x405F` reserved)**:
  - S2C `StatusEffectSync` (`0x4058`): owner-only at entry and when buffer `Version` or derived set changes (parallel arrays: id, stacks, remaining ms, full duration ms, magnitude, source kind, source id).
  - `CombatHit` appends trailing `StatusEffectId` (0 for direct hits).
