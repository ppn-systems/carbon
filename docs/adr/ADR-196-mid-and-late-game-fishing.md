# ADR-196: Mid- and late-game fishing rods, deep-water species and dishes

- **Date**: 2026-12-27
- **Status**: Accepted (by delegation of the owner, prompt 361)
- **Scope**: `resources/config/`, `resources/art/`, `resources/localization/`, `tools/balance-sim/`, `tests/engine/Carbon.Economy.Tests/`, `tests/desktop/Carbon.Desktop.Tests/`, `docs/world/fishing.md`, `docs/balance/`
- **Amends**: [ADR-083](ADR-083-fishing.md) (D4–D6), [ADR-186](ADR-186-the-long-way-up.md) (fishing band evaluation)
- **Amended by**: [ADR-209](ADR-209-waters-with-a-character.md) (weights, sizes, bait, rubbish, land fish, prices; D2–D5)

## Context

Fishing ([ADR-083](ADR-083-fishing.md)) stopped at Tier 3 (`crystal_rod`, `requiredLevel: 20`, 8 fish, 2 dishes), and `minnow` (`weight: 75`) bit across all five water depth tiers (`Shore`..`Abyss`), holding best fishing income flat at `92` gold/hour from stage `1` to stage `155` (`27 %` of hunting in `1–7`, collapsing to `2 %` in `75–155`). Meanwhile `FishingRewardModel.Measure` evaluated `table.Rods[^1]` once and copied that single hourly figure into every stage band regardless of `RequiredLevel`.

## Decision

- **D1 — Tier 4–6 rods (item IDs 495–497).** Add `silverthorn_rod` (Tier 4, `requiredLevel: 35`, `3.5–7 s` wait), `emberite_rod` (Tier 5, `requiredLevel: 55`, `3–6 s` wait) and `starfall_rod` (Tier 6, `requiredLevel: 75`, `2.5–5 s` wait) in `items.json`, `fishing.json`, `recipes.json` (recipes `239–241`, using `heartwood`, `amber_sap`, `silk_thread`, `gold_ingot` and tier ingots) and their matching families in `repair.json`.
- **D2 — Mid/late species and dishes (item IDs 498–509, recipes 242–251).** Trim `minnow` (`weight: 28`) out of `Deep` and `Abyss` to `["Shore", "Shallow", "Medium"]` while keeping `silver_herring` (`weight: 6`, `0–24`, `minRod: "wood_rod"`) in `Medium`, `Deep` and `Abyss` so every tier and hour remains non-empty. Add nine mid/late fish species (`ironfin_trout`, `gilded_koi`, `lantern_pike`, `frost_salmon`, `magma_bream`, `ember_snapper`, `starlight_marlin`, `abyssal_coelacanth`, `leviathan_oarfish`) and three cooked fish dishes (`seared_fillet`, `ember_bouillabaisse`, `starfall_feast`), with at least two stove recipes per new fish (`recipes.json` `242–251`) and spoilage entries in `food.json`.
- **D3 — Stage-gated balance.** `FishingRewardModel.Measure` evaluates each stage band using the highest-rank rod in `FishingTable.Rods` whose `RequiredLevel <= band.MinLevel` (naming that rod in `IncomeSourceRow.Basis`). `FishingTableTests` derives each rod's starting stage from `RequiredLevel` and enforces both the `<= 50 %` of monster-hunting gold ceiling (dry and in rain) from that stage onwards and `>= 18 %` of hunting income across bands.

## Alternatives considered

- **Raising Tier 1–3 fish prices globally.** Rejected: would break the `<= 50 %` hunting ceiling in early bands (`1–7`, `8–19`).
- **Adding new home-grown crops or cooking stations.** Out of scope; existing stove and `s_homeGrown` crops suffice.

## Consequences

- Fishing scales across mid and late stage bands (`~18 %–28 %` of hunting) while staying strictly `<= 50 %` of monster-hunting gold dry and in rain.
- Item IDs `495–509` and recipe IDs `239–251` are used (`510` and `252–260` remain free within the reserved blocks).
