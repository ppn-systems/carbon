# ADR-036: Status Effect Levels and Monster Effect Abilities

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-029](ADR-029-server-authoritative-status-effects.md) (D1, D3, D7, D8, D9, D10)
- **Amended**: 2026-12-26, [ADR-164](ADR-164-shots-and-spells-one-can-tell-apart.md) D5: a monster's telegraph takes the colour of its attack's sheet, not of its first effect (D10).
- **Scope**: `engine/Carbon.Combat/Statuses`, `resources/config/status_effects.json`, `contracts/`, `server/`, `desktop/`, `resources/localization`, `resources/art/ui`, `tests/`
- **Builds on**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md), [ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md), [ADR-033](ADR-033-hardcore-stamina.md)

## Context

ADR-029 shipped single-strength status effects and procs on five of nine monsters. The owner requested byte-encoded effect levels (I–N, Minecraft-style) and broader monster status abilities.

## Decision

- **D1, D2 — Byte levels (`1..255`)**: `ActiveStatusEffect.Level`, `StatusPulseEvent.Level`, wire, and persistence store a `byte` (0 normalizes to I). Definitions in `status_effects.json` add `maxLevel` (default 1) and linear per-level deltas (`magnitudePerLevel`, `moveSpeedMultiplierPerLevel` floored at `MinMoveSpeedMultiplier = 0.05`, `healthRegenMultiplierPerLevel` / `staminaRegenMultiplierPerLevel` clamped to `0..10`), baked in on apply. Shipped multi-level effects (max V): `poisoned` (+1 dmg/2 s/stack), `bleeding` (+0.5 dmg/1 s/stack), `slowed` (−0.1 speed); derived effects stay level I.
- **D3 — Stacking vs. levels (`StatusEffectBuffer.ApplyOrRefresh`)**:
  - `Strongest`: higher level replaces (full duration); lower ignored; equal falls back to ADR-029 strength.
  - `Refresh`: equal refreshes, higher upgrades + resets, lower ignored.
  - `Stack`: always adds stack up to `maxStacks` and takes max duration, keeping the higher level and its values so damage/pulse never drops on hit.
- **D6, D10 — Client UI & telegraphs**: Levels display as Roman numerals I–X (Arabic ≥ 11) via `[status_levels]` (`en.ini`/`vi.ini`); level I omits the numeral. Monster telegraphs (`MonsterEffectTints` / `StatusEffectTints.ForTelegraph`) tint to the monster's first proc color; blindness darkens screen edges proportionally.
- **D7, D8 — Monster procs & level scaling**: `monsterProcs` adds optional `level`, `durationSeconds`, and `minDamageFraction`. All 9 base monsters now proc (`wild_slime` slow 35% I, `slime_king` slow 50% II, `rock_golem` stun 100% ≥ 12% HP, `frost_wolf` bleed 30%/slow 20%/frostbite 25%, `ash_wraith` burn 30%/blind 15%, `skeleton_archer` poison 25%, `orc_shaman` weakness 35%, `orc_warlord` bleed 25%/stun 100% ≥ 15% HP, `crimson_demon` bleed 30% I/burn 25% II).
  - `procLevelScaling`: `{ "monsterLevelsPerEffectLevel": 15, "nightBonusLevels": 1 }`.
  - `effectLevel = clamp(proc.level + floor((monsterLevel − 1) / 15) + (night ? 1 : 0), 1, effect.maxLevel)`, using night state at hit time and existing `GameplayDomain.StatusProc`.
- **D9 — New effects (`status_<key>.cvg.json`)**:
  - `weakness` (id 11, Strongest, max III): 8 s, damage dealt ×0.75 (−0.1/lvl).
  - `blindness` (id 12, Strongest, max III): 5 s, AoI view radius ×0.5 (−0.1/lvl, min 0.25) authoritatively on server.
  - `burning` (id 13, Stack ×3, max V): 5 s, 1.5 dmg/s/stack (+1/lvl), lethal, `extinguishedByWater` (Shallow+ water, ADR-032).
  - `frostbite` (id 14, Refresh, max III): 6 s, 0.5 dmg/2 s (+0.5/lvl), non-lethal, stamina regen ×0.6 (−0.1/lvl).

## Wire & Persistence

- **D4 — Wire (`WireProtocol.Version` 2 → 3)**: `StatusEffectSync` (`0x4058`) appends `[SerializeOrder(7)] byte[] Levels`; `CombatHit` appends `[SerializeOrder(7)] byte StatusEffectLevel`. No new opcodes.
- **D5 — Persistence (no SQL migration)**: Reuses `status_effects` column with `v2;key:remainingMs:stacks:level;...` (unprefixed ADR-029 rows load as level I; level 0 skipped, > `maxLevel` clamped).
