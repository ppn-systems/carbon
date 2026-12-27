# 361 — Extend fishing progression with Tier 4–6 rods, deep-water species and dishes

> **Type:** feat
> **Scope:** engine/economy, resources, desktop/art, tools/balance-sim
> **Depends on:** 360 (and 363; shared `docs/balance/**`); active neighbours 346 part 2 (`docs/world/fishing.md`), 356 (`resources/localization/{en,vi}.ini`, `resources/art/**`), and 359 (`fix/359-faults-the-documents-showed`: if merged on `origin/master`, omit `unlockLevel` and `skillLevel` on new `recipes.json` entries per its D4)
> **Declared paths:**
> - `docs/adr/ADR-196-mid-and-late-game-fishing.md`
> - `docs/adr/ADR-083-fishing.md`
> - `docs/adr/ADR-186-the-long-way-up.md`
> - `resources/config/{items,fishing,recipes,food,repair}.json`
> - `resources/localization/{en,vi}.ini`
> - `resources/art/catalog.cvg.json`
> - `resources/art/items/*.cvg.json`
> - `tools/balance-sim/Carbon.BalanceSim/FishingRewardModel.cs`
> - `tests/engine/Carbon.Economy.Tests/{FishingTableTests,FishMarket}.cs`
> - `tests/desktop/Carbon.Desktop.Tests/TestData/item_art_baseline.json`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/world/fishing.md`
> - `docs/balance/**`

## Context

Fishing (ADR-083) currently stops at Tier 3 (`crystal_rod`, `requiredLevel: 20`, 8 fish, 2 dishes), and `minnow` (`weight: 75`) bites across all five water depth tiers (`Shore`..`Abyss`), holding best fishing income flat at `92` gold/hour from stage `1` to stage `155` (`27 %` of hunting in `1–7`, collapsing to `5 %` in `35–54`, `3 %` in `55–74` and `2 %` in `75–155`). Reserve **ADR-196** (amending ADR-083 D4–D6 and ADR-186), item IDs `495..510`, and recipe IDs `239..260` to add Tier 4, Tier 5 and Tier 6 fishing rods (`requiredLevel` `35`, `55` and `75`), mid/late deep- and abyss-water fish species, and higher-tier cooked fish dishes so fishing scales to roughly `20 %–35 %` of hunting across mid and late stage bands while strictly obeying the `<= 50 %` of monster-hunting gold limit (dry and in rain).

## Findings

- Verified: `FishingTableTests.Gold_FromFishing_RawOrCooked_IsAtMostHalfOfHuntingFromTheStageARodComesBy` (`tests/engine/Carbon.Economy.Tests/FishingTableTests.cs`) uses `FishMarket` (a simplex solver over raw sales and stove recipes, where `wheat`, `berries` and `wild_mushroom` are free home-grown ingredients and `WeatherRules.RainFishingWaitMultiplier` = `0.8` shortens waits in rain) to require every rod's best hourly gold to stay `<= (monster_gold / hunting_hours) / 2` in every `docs/balance/gold-bands.csv` band from the stage that rod becomes available (`1`, `8`, `20`, currently a hard-coded `switch` on `item.Code`).
- Verified: `FishingRewardModel.Measure` (`tools/balance-sim/Carbon.BalanceSim/FishingRewardModel.cs`) currently evaluates `table.Rods[^1]` once and copies that single hourly figure into every stage band (`1–7` through `75–155`). If a Tier 6 rod earning `~1,300+` gold/hour were evaluated in band `1–7` (`348` hunting gold/hour), `IncomeSourceRow.Check` (`1.5×` limit) would fire a critical `income-source` violation because `FishingRewardModel` ignores `ItemCatalogEntry.RequiredLevel`.
- Verified: `FishingTableTests.RollFish_BetterRod_OpensFishTheWorstRodNeverLands` requires strictly decreasing `MinWaitSeconds` and `MaxWaitSeconds` across `table.Rods`, and `LoadFromJson_TierWithNoFishAtSomeHour_IsRejected` requires every `WaterDepthTier` to have at least one `wood_rod`-catchable fish at every hour `0..23`.
- Verified: Every new item in `items.json` requires:
  1. A vector blueprint `resources/art/items/<code>.cvg.json` registered in `resources/art/catalog.cvg.json` (`ResourceTests`) and in `tests/desktop/Carbon.Desktop.Tests/TestData/item_art_baseline.json` (`ItemArtQualityTests.AllItems_GripAndScale_UnchangedFromBaseline`), satisfying `ItemArtShapeTests` (`<= 24` shapes, design box `[-10, 10]` with long side `>= 17.4`, centered within `0.5` when not `heldVisible`, `Fill >= 0.65` in every HUD slot, distinct silhouette `< 0.95` against all shipped items, dark `#0F172A` under-ring for any `ring` shape; rods use `heldVisible: true`, `heldRest: "rod"`, held geometry in `shapes` and coiled line/float in `iconShapes` like `crystal_rod.cvg.json`).
  2. `<code>.name` and `<code>.hint` in both `resources/localization/en.ini` and `vi.ini` inside existing sections (no duplicate `[section]` headers and no fixed bracketed keys such as `[C]`, per `LocaleFileStructureTests`, and no network jargon, per `PlayerTextJargonTests`).
  3. A source and a sink in `ItemReachabilityTests` (rods in `recipes.json` and their tier's family in `repair.json`; raw fish in `fishing.json`, `food.json` spoiling into `rotten_food`, and at least two cooking recipes each in `recipes.json` per ADR-083 D5; cooked dishes in `recipes.json` and `food.json`).
- Suspected: `none`

## Tasks

1. Write `docs/adr/ADR-196-mid-and-late-game-fishing.md` amending ADR-083 D4–D6 and ADR-186 (adding one dated pointer line in each), reserving item IDs from `495..510` and recipe IDs from `239..260`.
2. Add Tier 4 (`requiredLevel: 35`), Tier 5 (`requiredLevel: 55`) and Tier 6 (`requiredLevel: 75`) fishing rods (`ToolCapabilities.Fishing`), new mid/late fish species gated to those rods in deeper/biome/time windows (trimming `minnow` out of `Deep`/`Abyss` while keeping a low-weight all-day `wood_rod` fish in every water tier so no tier/hour is ever empty), and Tier 4–6 cooked fish dishes across `items.json`, `fishing.json`, `recipes.json`, `food.json` and `repair.json`. Use under-used crafting materials (such as `heartwood`, `amber_sap`, `silk_thread`, `gold_ingot` alongside tier ingots) in the new rod recipes.
3. Add compliant `.cvg.json` vector art blueprints for all new rods, fish and dishes, register them in `resources/art/catalog.cvg.json` and `tests/desktop/Carbon.Desktop.Tests/TestData/item_art_baseline.json`, and add English and Vietnamese localization entries in `resources/localization/{en,vi}.ini`.
4. Update `FishingRewardModel.Measure` so each stage band measures the highest-rank rod in `FishingTable.Rods` whose item `RequiredLevel <= band.MinLevel` (naming that rod in `IncomeSourceRow.Basis`), and update `FishingTableTests` (deriving each rod's judged starting stage from `RequiredLevel`, updating any `InlineData` snippet if `fishing.json` lines move without weakening validation, and asserting that mid/late bands achieve at least `15 %` of hunting dry while every rod stays `<= 50 %` of monster-hunting gold dry and in rain from its stage onwards).
5. Update `docs/world/fishing.md` (keeping `LivingDocumentTests` and `carbon-docs-style` D1 intact — do not add tables that duplicate raw config numbers if 346 part 2 has merged) and regenerate `docs/balance/**`.

## Constraints

- Every rod, dry and in rain (`WeatherRules.RainFishingWaitMultiplier`), must stay `<= 50 %` of `monster_gold / hunting_hours` in every band from its `RequiredLevel` onwards (`FishingTableTests`), while `FishingRewardModel` `Share` in bands `20–34`, `35–54`, `55–74` and `75–155` rises into `[0.18, 0.40]` (lifting `75–155` from `0.02` / `92` gold/h to roughly `0.20–0.35` / `1,000–1,500` gold/h).
- Do not add any new file to `ItemArtShapeTests` allowlists (`s_overTheLimit`, `s_offTheBox`); allowlists only shrink.
- Plausible wrong result 1: Leaving `FishingRewardModel.Measure` reading `table.Rods[^1]` for early bands `1–7` and `8–19` — a Tier 6 rod earning `1,200+` gold/h will exceed `1.5×` of band `1–7` hunting (`348` gold/h) and fail `BalanceSimTests` with a critical `income-source` violation.
- Plausible wrong result 2: Removing all `wood_rod` all-day fish from `Deep` or `Abyss`, which breaks `FishingTableTests.LoadFromJson_TierWithNoFishAtSomeHour_IsRejected`, or forgetting to add the new rods to `repair.json` / new fish to `food.json`, which breaks repair quotes or `ItemReachabilityTests`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `ADR-196` exists and ADR-083 / ADR-186 link to it.
- [ ] `FishingTableTests`, `ItemReachabilityTests`, `ResourceTests`, `ItemArtShapeTests`, `ItemArtQualityTests`, `LocaleFileStructureTests` and `LivingDocumentTests` all pass with zero allowlist additions.
- [ ] In `docs/balance/balance-report.md` and `docs/balance/income-sources.csv`, `fishing` `Share` is at least `0.18` in every stage band (`1–7` through `75–155`) and `0` critical violations appear in `docs/balance/violations.csv`.
- [ ] New/updated fishing economy and balance-sim tests pass, and fail when the change is reverted.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Wire packets, mini-games, new cooking stations, new `s_homeGrown` crops, or resolving the remaining `dead-material` warnings (362).
