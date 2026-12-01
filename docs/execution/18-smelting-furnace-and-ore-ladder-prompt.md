# Prompt #18 — Smelting: Furnace station, timed smelting with fuel, metal ore ladder, all metal gear needs ingots

## Findings & Evidence
- Owner request: "ores must be smelted before weapons can be crafted".
- Verified: smelting exists only as instant recipes at the combined `forge` station: `copper_ingot` (recipe 27: 2 copper_ore + 1 coal), `iron_ingot` (28: 2 iron_ore + 1 coal), `smelt_crude_iron` (29) — `resources/config/recipes.json`. `CraftingStation.Forge` is documented as "Smelting furnace and anvil" (`engine/Carbon.Items/Crafting/CraftingStation.cs:16-17`); there is no separate furnace, no smelt time, no fuel.
- Verified: only two metals exist — `copper_ore/copper_ingot` (tier 1) and `iron_ore/iron_ingot` (tier 1–2) in `resources/config/items.json`. Weapons/armour of tier 3–4 are made from `iron_ingot` + monster parts (recipes 38–41, 73), so there is no metal progression past iron.
- Verified: ore props already exist but drop the wrong things — `SilverVein` drops `iron_ore` and `GoldVein` drops `rough_gem` (`engine/Carbon.Items/Catalog/PropHarvestCatalog.cs:34-35`); `CrystalCluster` (16), `GlacialCrystal` (22) also exist (`engine/Carbon.Maps/Props/MapPropType.cs`), destructibility tiers in `engine/Carbon.Maps/Props/MapProp.cs:118-120`, biome placement in `engine/Carbon.Maps/Props/BiomePropTables.cs` (GoldVein at :169,:185,:211).
- Some recipes still produce metal-looking gear without ingots (e.g. bone/fang weapons at the workbench, recipes 14–15) — those are fine (non-metal); metal gear must use ingots.
- Prompt #13 (tier 4–6 gear) must build on the metals added here.

> Scope: `engine/Carbon.Items/` (crafting stations, smelting rules), `engine/Carbon.Maps/Props/` (ore placement/harvest), `server/Carbon.Application/World/` (furnace state + tick), `contracts/` (only if a furnace UI needs new packets → ADR + WireProtocol bump), `desktop/` (Furnace UI), `resources/config/` (items, recipes, structures, props, traders, loot), `resources/art/` (furnace structure, ores, ingots), `resources/localization/`, `docs/`, `tests/`.

=== PROMPT START ===

# ROLE
Gameplay Systems Engineer + Game Economy Designer (crafting/smelting), server-authoritative.

# GOAL
A real smelting step: players mine ore → smelt it in a **Furnace** (placeable structure) that takes **fuel** and **time** per ingot → forge gear at the **Anvil/Forge** from ingots. Metal progression has one metal per gear tier, and every metal weapon/armour/tool recipe requires ingots, never raw ore.

# TASKS
1. **ADR-053 "Smelting furnace"** (Accepted): separate Furnace from Forge/Anvil, timed smelt, fuel, offline behaviour, wire impact.
2. **Station**: append `CraftingStation.Furnace = 5` (stable enum, append only). Add a Furnace placeable structure (`structures.json`, recipe from stone/clay-like existing materials, art in `resources/art/structures/`, glowing light when lit via existing `PointLight`/prop light). Move recipes 27–29 (and any ore→ingot recipe) from `forge` to `furnace`; `Forge` = anvil only from now on (update enum doc comment).
3. **Timed smelting with fuel** (server-authoritative, per-furnace state persisted with the world/buildings store): input slot (ore stack), fuel slot, output slot. Each ingot takes `smeltSeconds` (data: copper 6s, iron 10s, higher metals longer); fuel values (data): wood_log 2 smelts, wood_plank 1, coal 8, `charcoal` (new, made from wood_log in the furnace) 6. Furnace keeps smelting while the player walks away (ticks on the world tick queue; zero per-tick allocation; only active furnaces tick). Output capped at stack size; stop when fuel/input runs out.
4. **Metal ore ladder** (ORIGINAL names except copper/iron; each with ore, ingot, icons, en/vi):
   | Tier | Ore → Ingot | Source |
   |---|---|---|
   | 1 | copper_ore → copper_ingot | CopperVein (existing) |
   | 2 | iron_ore → iron_ingot | IronVein (existing) |
   | 3 | iron_ingot + coal (×2 time) → `steel_ingot` | Furnace alloy |
   | 4 | `silverthorn_ore` → `silverthorn_ingot` | SilverVein (now drops this, not iron) — AlpinePeaks/FrozenTundra |
   | 5 | `emberite_ore` → `emberite_ingot` | new `EmberiteVein` prop (append to `MapPropType`) — VolcanicAshland/RedMesa |
   | 6 | `starfall_ore` → `starfall_ingot` | rare `StarfallVein` prop in endgame band (≥ 2500 tiles) any land biome, very low density |
   GoldVein: drop `gold_ore` → `gold_ingot` (decorative/jewellery + accessory crafting, sellable) instead of rough_gem (keep rough_gem as a low-chance bonus). Harvest-tier gating: higher veins need higher pickaxe `HarvestTier` (use existing PropDestructibility tiers).
5. **Recipes**: every metal weapon/armour/tool recipe consumes ingots of its tier (audit all recipes; list changes in PR). Existing iron-tier gear stays iron; existing tier 3 metal gear → steel_ingot. Add Furnace recipes; keep anvil (forge) recipes for gear.
6. **Furnace UI** (desktop): three slots + progress arrow + fuel flame meter; uses existing inventory drag/drop; localized. If new packets are required, add them per `carbon-packets` (pooled), bump `WireProtocol.Version` (coordinate: prompt #16 also bumps to 13 — take the next free number at merge time and note it in the ADR).
7. **Economy**: traders buy ores/ingots at tier-scaled prices; ingots sell for more than the ore+fuel they need; update `docs/economy.md` with a smelting table.
8. **Docs**: `docs/smelting.md` (stations, times, fuel table, ore ladder, where each ore spawns, pickaxe tier needed).
9. **Tests** (deterministic, tick-stepped):
   - `Furnace_SmeltsOneIngotPerSmeltTime_ConsumingFuel`
   - `Furnace_StopsWhenFuelOrInputRunsOut`
   - `Furnace_KeepsSmeltingWhilePlayerAway`
   - `Furnace_OutputFull_PausesWithoutLosingItems`
   - `Recipes_EveryMetalGear_UsesIngotsNotOre`
   - `PropHarvest_SilverVein_DropsSilverthornOre` / `..._GoldVein_DropsGoldOre`
   - `OreLadder_HigherVeins_RequireHigherPickaxeTier`
   - `Furnace_ActiveTick_AllocatesNothing` (Release allocation guard pattern used in repo)

# CONSTRAINTS
- Original names for new metals. Zero allocations on the world tick. Layer boundaries per AGENTS.md. Append-only enums.
- Coordinate with concurrent PRs (#13 gear, #16 enchanting) on `items.json`/`recipes.json`: merge origin/master on conflicts, never force-push.
- Follow `carbon-engine-ecs`, `carbon-handlers`, `carbon-packets`, `csharp-style`, `performance-aot`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] ADR-053 Accepted; `CraftingStation.Furnace` exists; Furnace placeable + UI.
- [ ] 6-step metal ladder with ores/ingots/icons/props; all metal gear recipes use ingots.
- [ ] All named tests pass.
- [ ] `dotnet build`/`dotnet test` for Engine, Server, Host, Contracts, Desktop test slnx (Release) → 0 warnings, no new failures.
- [ ] Commit `[exec/18]`; draft PR to `master` with smelting/fuel tables, recipe audit list, screenshots of Furnace UI and new ore/ingot icons.

=== PROMPT END ===
