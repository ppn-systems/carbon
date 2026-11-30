# ADR-018: Rest Need — Sleep and Sit

- **Date**: 2026-11-26
- **Status**: Accepted
- **Scope**: `contracts/`, `engine/Carbon.Survival`, `server/`, `desktop/`, `resources/config/needs.json`, `tests/`, `docs/`

## Context

`NeedsComponent.Rest` (Tired / VeryTired / Exhausted) was shipped disabled in `needs.json` because players had no way to recover rest. Enabling it ties recovery to sitting and `wood_bed` structures with `BuildingGrid.IsRoofedAt` enclosure checks.

## Decision

- **D2 — Engine & Penalties (`needs.json`):** Add `NeedsActivity.Sleeping`, enable `restEnabled = true`, and add `sitRecoveryMultiplier` (`0.3`), `comfortRecoveryMultiplier` (`1.5`), `bedReachTiles` (`1.6`), and `veryTiredSpeedScale` (`0.93`). Recovery is `restRecoveryPerMinute` (`10`) × `0.3` (sit), `1.0` (sleep), or `1.5` (comfortable); VeryTired scales speed/attack by `0.93`; Exhausted scales by `0.85` and blocks HP regen; food drains at resting rate while sleeping.
- **D3 — Server Authority:** `TrySetResting(true)` selects `SleepingComfortable` if an intact roofed `wood_bed` (`IsRoofedAt`) is within `bedReachTiles`, `Sleeping` if unroofed bed, else `Sitting`. Movement, real attacks, harvest/build actions, damage, death, or bed destruction wake the player.
- **D5 — Client:** `T` toggles rest (`IGameplayController.TryToggleRest`); vitals cluster adds a fifth rest bar.

## Wire & Persistence

- **Wire (D1):** Tick-queued C2S `EntityRestRequest` (`EntityOpCode.RestRequest = 0x1205`, `bool Rest`, ADR-017) returning `MutationResult`; `RestMode` (`None`, `Sitting`, `Sleeping`, `SleepingComfortable`); append `Rest`, `MaxRest`, `RestState`, `RestMode` to `PlayerStatsSync` (orders 25–28).
- **Persistence (D4):** Append `CharacterRecord.NeedsRest = -1` (never saved sentinel). Migration `0007_character_rest` adds `needs_rest REAL NOT NULL DEFAULT -1` in SQLite and PostgreSQL (clamped `0..RestMax`, paused offline).
