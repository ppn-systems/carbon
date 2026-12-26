# ADR-056: Levelling time against gear grind targets

- **Date**: 2026-12-01
- **Status**: Superseded by [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md)
- **Scope**: `resources/config/progression.json`, `resources/config/economy.json` (`designTargets`), `docs/gameplay/progression.md`, `docs/balance/README.md`, `tools/balance-sim/Carbon.BalanceSim`.

## Context

Three owner targets were set separately, and the whole-game simulation (`tools/balance-sim`, `docs/balance`, prompt #22) shows they cannot all hold:

1. **Time to level**: L1 → 99 in ~100 h (`docs/gameplay/progression.md` §5, `TimeToLevelSimulationTests`, 80–120 h).
2. **Gear grind**: a tier's armour set and weapon take 3–6 h (tiers 1–2), 15–30 h (3–4) and 50–100 h (5–6) to farm (`GearEconomyTests.GearCost_HoursToObtain_MeetsGrindTargets`). That is at least 136 h for all six tiers.
3. **Prompt #22 timing**: each tier's kit is worn within 30 % of its level band (minimum 2 levels), never more than 30 % early, and no tier is skipped.

The time-to-level model also kills normal-rank monsters only. With the rank rolls of ADR-048, an Elite or higher rank pays `eliteMultiplier` ×2 on top of the rank's ×2.2–5 XP (#283). The real game therefore levels faster than §5 says: the simulation reaches level 99 in 62–72 h (5 run keys).

Measured on the shipped config: the character outlevels every tier. No kit is complete inside its band, and one slot skips tier 5 (`docs/balance/balance-report.md`, `gear-missed` and `tier-skip`).

Kits do arrive on time when levelling is slowed. A trial curve of ~320 h (L1 `xpToNext` 14,500, L98 5.26M) put every kit inside its band with no skip, though five of six were still more than 30 % late. Meeting the 30 % rule fully needed ~700 h.

## Decision (proposed; the owner chooses one)

- **D1 (keep gear targets, retarget levelling)**: Lengthen `xpToNext` so each band lasts about 3.3× its kit's grind: about 4–7 h for levels 1–7, 15–25 h for 8–19, 50–100 h each for tiers 3–4, and 170–330 h each for tiers 5–6. That is roughly 500–800 h to level 99. Update §5 and `TimeToLevelSimulationTests`, and fit a smooth curve (geometric between anchors, no flat spans).
- **D2 (keep ~100 h, retarget gear)**: Cut kit material and gold costs about 4× (tiers 1–2: about 1 h, tiers 3–4: about 4–8 h, tiers 5–6: about 12–25 h) and loosen `GearCost_HoursToObtain_MeetsGrindTargets` to match.
- **D3 (keep both, relax #22 timing)**: Accept kits late in their band (or finished in the next one) and drop the 30 % rule. Players then spend most of a band under-geared.

Until the owner decides, `gear-missed`, `gear-late` and `tier-skip` stay **critical** in the report. `BalanceAnalysis.PendingOwnerDecision` lists them against this ADR, so CI does not block on a decision it cannot make. Every other critical rule (OP builds, early gear, inflation) must hold.

## Alternatives Considered

- **Tuning `xpToNext` alone without an ADR**: rejected in review of #284. It silently replaces target 1 and loosens its test.
- **Reducing rank XP in code (#283)**: moves levelling toward the documented 100 h. It does not resolve the conflict, because the gear grind still totals more than 100 h.

## Consequences

- With D1: a much longer game, and the gear grind targets stay intact. Repairs and death losses stop eating late income because the kit arrives on time (`docs/balance/README.md`).
- With D2: shorter gear grind; forge and enchant become the long-term sinks.
- With D3: no data change. The report keeps showing late kits.
- After the decision, remove the three entries from `PendingOwnerDecision` and set this ADR to `Accepted`.

## Resolution (Superseded by [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md))

[ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md) superseded the fixed `1..99` player level curve and retired player `requiredLevel` / `unlockLevel` locks on equipping and crafting:

1. Characters progress through uncapped 64-bit **`Power` (`SM`)** and **`Potential` (`TN`)** across 12 Dark Fantasy Power Realms (`forsaken_stray` → `abyssal_elder_god`), while monster difficulty and anti-farm scaling map from `ProgressionConfig.GetEquivalentStage(power)`.
2. Because gear and recipes are no longer gated or retired by rigid player level bands (`1–7`, `8–19`, …, `75–99`), players craft and equip each tier's kit (`1..6`) in order as soon as they gather its materials (`GearGrindModel` targets: `3–6 h` tiers 1–2, `15–30 h` tiers 3–4, `50–100 h` tiers 5–6) without out-levelling or skipping tiers.
3. `gear-missed`, `gear-late`, and `tier-skip` are removed from `BalanceAnalysis.PendingOwnerDecision` and enforced directly against sequential tier completion in `Carbon.BalanceSim`.
