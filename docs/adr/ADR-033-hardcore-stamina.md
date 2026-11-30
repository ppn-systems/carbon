# ADR-033: Hardcore Stamina — Every Physical Action Costs

- **Date**: 2026-11-27
- **Status**: Accepted (Amended 2026-11-27: playable tuning & free whiffs)
- **Scope**: `resources/config/stamina.json`, `engine/Carbon.Survival/Stamina`, `contracts/Carbon.Contracts.Items`, `server/`, `desktop/`, `resources/localization/`, `tests/`

## Context

Previously, only skills spent stamina; melee swings, tool swings, bare-hand gathering, bow shots, building, and demolition were free, while sprint (22/s) and regen (18/s with no delay) were hardcoded on both server and client. This ADR moves all stamina rules into a synced config document (`stamina.json`), gates physical actions through a shared `StaminaMeter`, adds exhaustion, and tunes rates so stamina paces combat and gathering without soft-locking or feeling overly punishing.

## Decision

- **D1 — Config (`resources/config/stamina.json`)**: Synced, hot-reloadable ADR-014 config (embedded default in `Carbon.Survival`, validated against `items.json`). Replaces all hardcoded desktop/server rates.
- **D2 — `StaminaMeter` (`engine/Carbon.Survival/Stamina`)**: Shared struct used authoritatively on server `PlayerState` and predictively on client (`MultiplayerSession.Stamina.cs`). Supports `TrySpend(cost)`, `TryDrain(amount)`, and `Regenerate(dt, max, rate)` (counts down `regenDelaySeconds`, then regens at still/moving × resting × fatigue × hunger × status-effect scale, floored at `minimumRegenScale` 0.25).
- **D3, D4 — Refuse & exhaust**: An unaffordable action is refused (no damage, wear, cooldown, or projectile) and triggers exhaustion. While exhausted, stamina-costing actions, sprint, and build work are blocked until stamina recovers to `exhaustedRecoverFraction`. Free actions (walking, eating, consumables, kit placement, mana staffs) stay available.
- **D5 — Action costs (server tick lock)**:
  - **Primary swings & harvest**: Melee, tool, and bare-hand swings pay `StaminaConfig.GetSwingCost` only when reaching a monster or destructible prop/structure (`PropHarvestService.HasStrikeTarget`, per 2026-11-27 amendment); whiffs cost 0 (allowed while exhausted) but still trigger cooldown. Bows pay on release; `TryHarvestProp` always pays (refusal returns `OpStatus.RateLimited`); staffs cost 0 stamina.
  - **Skills**: `SkillSpec.StaminaCost` routed through `StaminaMeter`.
  - **Sprint & build/demolition**: Continuous drain per tick (`sprintDrainPerSecond`, `buildWorkPerSecond`); building pauses while exhausted.
  - **Regen, death & respawn**: Regens when not sprinting (moving = velocity > 1 px/s; resting = sitting/sleeping per ADR-018). Dead players neither spend nor regen; respawn refills stamina and clears exhaustion. Exhaustion/delay are not persisted.
- **D7 — Client**: `SyncedStaminaConfig` + `StaminaMeter` predict sprint/regen (`PlayerStatsSync` corrects value). Locally blocks exhausted shots/harvests (melee/tool swings sent to server since hit/whiff is server-known); flashes red 0.6 s on `RefusalCount` increase; pulses dull ochre while exhausted (`[stamina]` localization).
- **D8 — Integration seams**: Status effects (ADR-029) scale regen via `StaminaRegenContext.EffectScale`; swimming (ADR-032) drains `swimDrainPerSecond` (5) via `TryDrain`.

## Tuned Values (`stamina.json`, 2026-11-27 amendment)

| Field | Original | Amended |
| :--- | ---: | ---: |
| `sprintDrainPerSecond` | 16 | 12 |
| `regenDelaySeconds` | 1.75 | 1 |
| `regenPerSecondStill` / `Moving` | 6 / 3 | 14 / 8 |
| `exhaustedRecoverFraction` | 0.35 | 0.25 |
| `swingCosts` (bareHand / melee / tool / ranged / spell) | 4 / 9 / 9 / 6 / 0 | 2 / 5 / 5 / 4 / 0 |
| `itemSwingCosts`: wood axe / pickaxe / sword | 8 / 8 / 6 | 4 / 4 / 4 |
| `itemSwingCosts`: stone axe / iron axe | 9 / 10 | 5 / 6 |
| `itemSwingCosts`: stone pickaxe / crystal pickaxe | 10 / 12 | 6 / 7 |
| `itemSwingCosts`: copper / iron / demon cleaver / ember blade | 8 / 10 / 14 / 15 | 5 / 6 / 8 / 9 |
| `itemSwingCosts`: hunting / bone / crystal bow | 6 / 7 / 8 | 4 / 4 / 5 |

Unchanged: `swimDrainPerSecond` 5, `buildWorkPerSecond` 4, `restingRegenMultiplier` 1.5, `fatigueRegenScale` (`0.8 / 0.6 / 0.4`), `hungerRegenScale` (`0.85 / 0.6 / 0.4`), `minimumRegenScale` 0.25.

## Wire & Persistence

- **D6 — Opcode (`0x4088–0x408F` reserved)**: S2C `StaminaStatusSync` (`0x4088`) carries `bool Exhausted` and `uint RefusalCount`, sent only on change (stamina value stays in `PlayerStatsSync`).
- **Persistence**: None.
