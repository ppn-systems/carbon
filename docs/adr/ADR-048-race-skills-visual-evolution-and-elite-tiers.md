# ADR-048: Race-Based Active Skills, 5-Slot HUD Bar, Visual Evolution, Raster VFX Pack, Monster Elite Tiers & Land Bosses

- **Date**: 2026-11-29
- **Status**: Accepted
- **Amends**: [ADR-005](ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md), [ADR-008](ADR-008-standardized-nine-slice-ui-ranged-combat-and-station-forging.md), [ADR-013](ADR-013-entity-attack-phase-packet.md), [ADR-030](ADR-030-classless-empty-handed-start.md), [ADR-036](ADR-036-status-effect-levels-and-monster-effect-abilities.md), [ADR-039](ADR-039-no-save-compatibility-before-release.md)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Combat`, `engine/Carbon.Creatures`, `server/`, `desktop/`, `resources/`, `tests/`

## Context

Classless starts (`HeroArchetypeClass.None`, ADR-030) left class-gated skills unreachable. This ADR moves skill access to **Race** (`races.json`, ADR-042), adds a 5-slot HUD skill bar with rank-tiered raster VFX evolution, and introduces random monster elite ranks plus two land bosses.

## Decision

- **D1 — Raster VFX Atlas (`resources/vfx/`)**: Repacked *Super Pixel Effects Gigapack (Free v3.3.0)* (Will Tice / unTied Games, credited in localization/docs/README) into `<= 2048×2048` sheets with AOT-serialized `resources/vfx/vfx.json` (`ResourceTests` allows `"resources/vfx/"`; `resources/art/` stays 100% `.cvg.json`). `SpriteVfxRenderer` plays 15 FPS via `SpriteBatch` with `ActionVfxRenderer` headless fallback.
- **D2 — Race-gated skills (`resources/config/skills.json`)**: Synced ADR-014 config (`SyncedSkillCatalog`) defining `AllowedRaceIds`, `MinLevel`, `EffectKind`, `ScalingMode`, `AnimArchetype`, costs, rank scaling, and `VisualTiers[3]`. Human (`raceId = 1`) accesses all 9 shipped skills (`ArcStrike`, `SelfRestore`, `ProjectileVolley`, `DashStrike`, `DelayedZone`, `SelfBuff`).
- **D3 — 5-slot skill bar & keybinds**: `CharacterProgressionState` tracks 5 slots (`EquippedSkillSlots`). `SkillBarWidget` centers above `VitalsClusterWidget` (auto-aiming directional skills at target/facing on click); `[keybinds]` in `settings.ini` replaces hardcoded `Q`/`R`/`V`.
- **D5 — Monster elite ranks (`MonsterRank` 0..4)**: `MonsterSpawnerSystem` rolls `0 Normal` (`1.0x`, basic attacks only), `1 Veteran` (`1.35x HP`, `1.15x DMG`, `1.05x Armor`), `2 Elite` (`1.85x HP`, `1.32x DMG`, `1.06x Spd`, `1.8x XP`), `3 Champion` (`2.65x HP`, `1.55x DMG`, `1.10x Spd`, `+1` status lvl, `2.8x XP`), `4 Mythic` (`3.80x HP`, `1.85x DMG`, `1.15x Spd`, `+2` status lvl, `4.5x XP`). Named elites enforce `>= 2`; bosses use `5`.
- **D6 — Land bosses & multi-phase AI**: Expands `AttackProfile` (`RequiredRank`, `Min/MaxHpFraction`, `ProjectileCount`, `SpreadDegrees`, `VisualVfxId`, `CastVfxId`, `SelfHealFraction`, `SummonMonsterId/Count`, `OnHitEffect`), `AttackHitList` capacity (`4 → 16`), and `spawning.json → bossLairs[]`: `abyss_leviathan` (Phase 2 Tempest + `abyss_eel`), `crimson_overlord` (`VolcanicAshland`/`RedMesa`, `115`), `glacial_titan` (`FrozenTundra`/`AlpinePeaks`, `116`).

## Wire & Persistence

- **D3, D4, D5, D6 — Wire (`WireProtocol.Version = 9`)**: New C2S `EntityEquipSkill` (`0x1206`); `PlayerStatsSync` appends `[29] ushort[] EquippedSkillIds`; `SkillCastBroadcast` appends `[4] byte SkillRank` (Tier 1: 1–2, Tier 2: 3–4, Tier 3: 5); `EntitySpawn` appends `[25] byte MonsterRank`; `EntityAttackPhase` appends `[12] byte VisualVfxId`.
- **Persistence**: `CharacterProgressionBinaryCodec` bumped to `FormatVersion = 2` for `EquippedSkillSlots`.
