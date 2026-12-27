# 362 — Add recurring consumable, upgrade and repair sinks for dead materials

> **Type:** feat
> **Scope:** resources/config, tools/balance-sim
> **Depends on:** 361 (and through it 363 and 360; runs after all three merge so drop and craft ledgers are final); active neighbours 358 (mine yields and `resources/config/loot.json`), 346 part 2 (`docs/gameplay/economy.md`, `docs/balance/README.md`), and 359 (`fix/359-faults-the-documents-showed`: if merged on `origin/master`, omit `unlockLevel` and `skillLevel` on new `recipes.json` entries per its D4)
> **Declared paths:**
> - `resources/config/{recipes,enhancement,repair,economy,progression}.json`
> - `tools/balance-sim/Carbon.BalanceSim/{Supplies,Forging,ProgressionSimulator,Workshop}.cs`
> - `tests/tools/Carbon.BalanceSim.Tests/**`
> - `tests/engine/Carbon.Economy.Tests/**`
> - `docs/balance/**`
> - `docs/gameplay/{economy,enhancement}.md`

## Context

`docs/balance/violations.csv` records 20 `dead-material` warnings (`MaterialUseModel.Check`: resources with `Obtained >= 100` and lifetime `UsedShare < 5 %`, including `stone_chunk`, `bone_dust`, `orc_tusk`, `gold_ore` at `0.0 %`, `bone` and `crude_iron` at `0.1 %`, `gnoll_hide` `0.2 %`, `yeti_fur` `0.4 %`, `moth_dust` `1.1 %`, `gold_ingot` `2.2 %`, `heartwood` `2.5 %`, `rope` `2.6 %`, `beast_pelt` `3.0 %`, `reaver_shell` `3.1 %`, `silk_thread` `3.4 %`, `lurker_hide` `3.6 %`, `enchant_scroll_ancient` `3.8 %`, `amber_sap` `4.4 %`, `copper_ore` `4.6 %`, `iron_ore` `4.8 %`). Using existing crafting, smelting, enhancement and repair systems only (no new item IDs, C# gameplay features or wire packets; reserve recipe IDs `261..285` in `resources/config/recipes.json`), give every surplus material a recurring sink and align `tools/balance-sim` with realistic player upkeep so `docs/balance/violations.csv` reaches **0 critical and 0 warnings**.

## Findings

- Verified: Three simulator blind spots in `tools/balance-sim/Carbon.BalanceSim` currently suppress consumption of already-shipped sinks:
  1. `Supplies.Stock` calls `Workshop.TryBuyFromStock` (`CraftPlanner.TryPlan`) for `s_stockConsumableCrafts`, including `"stone_brick"` (`ItemCategory.Resource`). Whenever `1..89` `stone_brick` already sit in `Stock` (from quests or treasure maps), `TryPlan` takes `1` `stone_brick` from `Stock` without touching `stone_chunk` and `CraftPlan.KeepsResourceFloor` rejects `remaining < 90`, permanently deadlocking `stone_brick` crafting (`stone_chunk` stays at `0` used out of `5,125`). Calling `TryCraftForStock` (`TryPlanCraft`) ignores held output units and checks the floor on ingredients only.
  2. In `ProgressionSimulator.Tick`, `_forging.Forge()` and `_forging.Enchant()` run immediately before `_supplies.Stock(level, hours)` and spend the wallet down to `Purse.Spare()`, leaving `Purse.GoldAboveRepairs()` at `0` for most of the 365-hour run and starving any `Supplies.Stock` craft that pays a station fee, while surplus `copper_ore`, `iron_ore`, `crude_iron` (recipe `29` `smelt_crude_iron`) and `gold_ore` (recipe `81` `gold_ingot`) are never smelted once `Stock` holds ingots from drops.
  3. `Forging.Enchant` (`tools/balance-sim/Carbon.BalanceSim/Forging.cs`) only enchants `state.Hero.Weapon` (`4` lines total at Tier 6 = `4` `enchant_scroll_ancient` used out of `104` obtained, `3.8 %`) and never enchants completed kit armour slots (`Chest`, `Legs`, `Head`, `Feet`).
- Verified: `resources/config/recipes.json` (`169..192`) already establishes repeatable `alchemy` and `workbench` refinement/brewing recipes producing existing consumables and scrolls (`greater_health_potion`, `ember_tonic`, `dungeon_ward_elixir`, `mana_tonic`, `resin_salve`, `silk_bandage`, `venom_draught`, `soul_lantern`, `home_recall_scroll`, `forge_ward_scroll`, `blessed_forge_scroll`, `enchant_scroll_minor`, `enchant_scroll_greater`), and `resources/config/enhancement.json` (`levels[].materials`) already supports per-step bonus materials read by `ForgeEnhancer` and `Forging.MaterialsOf`.
- Verified: `SmeltingArbitrageTests` requires every `"furnace"` recipe in `recipes.json` to remain strictly `1` input to `1` output (`SmeltingTable_EveryOre_SmeltsOneToOne`) and never mint gold via trader buy-smelt-sell; `GearEconomyTests.GearCost_HoursToObtain_MeetsGrindTargets` checks tier grind hours; and ADR-186 judges `pacing`, `realm-hours` and `kit-ore` across keys `22, 1, 2, 3, 4`.
- Suspected: `none`

## Tasks

1. Fix the three simulator upkeep gaps in `Supplies`, `Forging` and `ProgressionSimulator`: use `TryCraftForStock` for masonry/ore-smelting surplus refinement above safe resource and `coal` floors (so `coal` and kit reagents are never starved before `Wardrobe` / `Forging`), allow `Forging.Enchant` to enchant completed kit armour pieces once the weapon is enchanted and spare gold covers it, and ensure hourly `Supplies.Stock` upkeep is not permanently starved by `Forge()` while keeping weapon repair, kit completion and `+10` forge milestones intact.
2. Add/tune recurring consumable, alchemy, masonry, repair or high-level (`+6..+9`) forge step material sinks in `resources/config/recipes.json` (recipe IDs `261..285`, on `workbench`, `alchemy`, `stove` or `forge` — never non-1:1 on `furnace`) and, if helpful, `enhancement.json` / `repair.json` / `economy.json:playerModel`, consuming surplus open-ended monster drops (`bone`, `bone_dust`, `orc_tusk`, `gnoll_hide`, `yeti_fur`, `moth_dust`, `beast_pelt`, `reaver_shell`, `lurker_hide`) and gathered/refined materials (`stone_chunk`, `crude_iron`, `copper_ore`, `iron_ore`, `gold_ore`, `gold_ingot`, `heartwood`, `amber_sap`, `rope`, `silk_thread`) into existing consumables, masonry and scrolls stocked in `Supplies`.
3. Verify that no new recipe creates a vendor-buy -> craft -> trader-sell arbitrage loop (output max trader sell value must stay strictly below buyable ingredient list cost plus `PriceBook.GetCraftingFee`), and that materials currently sitting at `5 %–12 %` usage (`enchant_scroll_greater`, `steel_ingot`, `swamp_toxin`, `rough_gem`, `scorpion_venom`, `chitin_plate`, `coal`) do not drop below `5 %`.
4. Regenerate `docs/balance/**` (adjusting `progression.json:experience.kill.farStages.growthPerStage` only if ADR-186's printed three-decimal fit changes), update `docs/balance/README.md` (removing the now-resolved items from its "Accepted warnings" section) and `docs/gameplay/{economy,enhancement}.md` if needed (obeying `LivingDocumentTests`), and add a regression assertion in `tests/tools/Carbon.BalanceSim.Tests/BalanceSimTests.cs` asserting `data.Violations` has zero `dead-material` (and zero total) violations on the standard/fast profile, plus a recipe non-arbitrage test in `tests/engine/Carbon.Economy.Tests/**`.

## Constraints

- Zero new item IDs (`items.json` is outside `Declared paths`), zero wire/schema changes, and zero non-1:1 `"furnace"` recipes (`SmeltingArbitrageTests`).
- Keep `0` critical violations across all five ADR-186 judged keys (`22, 1, 2, 3, 4`), `SkippedSlots == 0` for all 6 gear tiers, `gold-sinks` and `gold-inflation` green in every band, and `GearCost_HoursToObtain_MeetsGrindTargets` green.
- Plausible wrong result 1: Smelting surplus `copper_ore` / `iron_ore` / `crude_iron` / `gold_ore` without a dedicated reserve floor on `coal` — burning all held `coal` forces `CraftPlanner` to buy vendor `coal` or delays `silverthorn`/`emberite`/`starfall` smelting and distorts `gold-sinks`.
- Plausible wrong result 2: Adding a workbench/alchemy recipe whose output sells to a `35 %` specialist trader (`traders.json`) for more than its vendor-buyable ingredients + crafting fee, creating infinite gold arbitrage.
- Plausible wrong result 3: Over-transmuting `enchant_scroll_greater` or `steel_ingot` so its own `UsedShare` drops under `5 %` and replaces an old `dead-material` warning with a new one.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release` finishes with **0 critical and 0 warnings** (`docs/balance/balance-report.md` Violations section reads `None.`, and `docs/balance/violations.csv` contains only the header row).
- [ ] Every resource with `Obtained >= 100` in `docs/balance/materials.csv` has `used_share >= 0.0500`.
- [ ] All five ADR-186 judged keys (`22, 1, 2, 3, 4`) have `0` critical violations.
- [ ] New non-arbitrage test in `Carbon.Economy.Tests` and zero-violations assertion in `BalanceSimTests` pass, and fail when the change is reverted.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New item archetypes (`items.json`), new C# server systems (guild tribute, buy orders, structure upgrade levels, ammunition types), fishing tables (361), monster stats (363) or bounty ticket rules (360).
