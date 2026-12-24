# ADR-042: Data-Driven Races, Body Types and Character Looks

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-014](ADR-014-server-authoritative-config.md), [ADR-030](ADR-030-classless-empty-handed-start.md), [ADR-005](ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)
- **Scope**: `contracts/Carbon.Contracts.Identity`, `contracts/Carbon.Contracts.Entities`, `engine/Carbon.Progression/Races`, `server/`, `desktop/`, `resources/config`, `resources/art`, `resources/localization`, `tests/`

## Context

Previously, character appearance was a single packed byte (`AppearancePreset`) with hardcoded palettes/overlays and no concept of race or body type, overloading `EntitySpawn.ArchetypeId` for remote players. The owner requested proper support for female body types and future races.

## Decision

- **D1, D7, D10 — `resources/config/races.json` (synced, append-only)**: Defines races (`id` 1..65535, `code`, `nameKey`), `bodies[]` (`id` 0..255, `rig` `.cvg.json` path), up to 16 `options[]` (`role` + palette `colors` or rig `part`), and `statModifiers` (±10000). Validated by `RaceCatalog`; hot reloads cannot remove races, bodies, options, or choices (`RaceCatalog.RequireCompatibleWith`), and recompute connected players' stats. Ships Human (`1`) with male body (`0`) and the 4 existing appearance options. New races require only config, `.cvg.json` art (`catalog.cvg.json`), and `en.ini`/`vi.ini` keys.
- **D2, D3, D8 — Authoritative looks & race stats**: Unmanaged `CharacterLook` (`RaceId`, `BodyType`, ≤ 16 option indices) is validated on character creation via `RaceCatalog.Check` (rejects invalid looks with `OpStatus.Invalid`). `CharacterStatCalculator.Compute` and `ProgressionConfig.ComputeStats` apply `statModifiers` once before gear.
- **D9, D11, D12 — Shared skeleton & creator**: All body rigs share `VectorBoneId` bones/clips (borrowing clips via `"animationsFrom"` and fitting chest/cape via `torsoWidthScale`; `BodyRigParityTests` enforces parity). `CharacterLookResolver` resolves rig + `CharacterPalette` from `races.json` (falling back to first rig/default palette on unknown race). Creator UI dynamically renders race, body type, and option rows from config.

## Wire & Persistence

- **D4, D5 — Persistence (`0022_character_look`)**: SQLite & PostgreSQL migration adds `characters.appearance` (`CharacterLookBinaryCodec` v1: `[version=1][raceId u16 LE][bodyType u8][count u8][option u8 × count]`), backfills from `appearance_preset` via `LegacyAppearanceMigration.ToLook` (Human 1, male 0), and drops `appearance_preset`. Never overwritten by `SaveBatchAsync`.
- **D6 — Wire (`WireProtocol.Version = 8`, no new opcodes)**: Removes `AppearancePreset` from `CharacterCreate` (`[1]`), `CharacterSummary` (`[8]`), and `CharacterEnterWorld` (`[10]`), leaving gaps. Appends `RaceId` (`ushort`), `BodyType` (`byte`), `AppearanceOptions` (`byte[]`) to `CharacterCreate` (`[3..5]`), `CharacterSummary` (`[11..13]`), `CharacterEnterWorld` (`[26..28]`), and `EntitySpawn` (`[22..24]`; `ArchetypeId = 0` for players). Outbound sink reuses pooled options arrays to avoid steady-state allocations.
