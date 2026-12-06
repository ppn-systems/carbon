# Carbon Economy Model

Server-authoritative currencies, loot, crafting, and gold sinks. All tuning lives in `resources/config/{items,loot,recipes,economy,repair}.json` and is verified by `tests/engine/Carbon.Economy.Tests`.
Code: `engine/Carbon.Economy` (wallet, loot, vendor, fees), `engine/Carbon.Items` (catalog, recipes, atomic crafting).

## 1. Core Invariants

1. **Faucets vs sinks**: Faucets (monster gold, vendor sales, diamonds) are balanced by sinks (vendor spread, consumable upkeep, repair fees, station fees, death drops) targeting **35–60% sink share** from level 10+.
2. **Sub-linear income**: Gold grows as `level^0.6`; gear prices and repair/fee sinks scale by tier.
3. **No arbitrage**: Vendors buy at `100%` (consumables scale up to `790%` by level band) and pay `floor(25%)` on sell. Crafting never destroys base value (`outputs >= ingredients`).
4. **Gray mob rule**: Monsters > 8 levels below the player are *trivial* (20% gold, 0 diamonds, no pity progress).
5. **Deterministic & server-authoritative**: Rolls use `DeterministicRandom` seeded with the server-only epoch subkey ([ADR-026](adr/ADR-026-server-secret-gameplay-entropy.md)).
6. **Atomic mutations**: Wallet, vendor, and craft operations commit all-or-nothing on the world tick thread, returning `OpStatus` + reason (`EconomyError` / `CraftFailure`).

## 2. Currencies (`Carbon.Economy.Currency`)

Stored in `Wallet` (not inventory slots): **Gold** (cap `2,000,000,000`), **Diamond** (cap `1,000,000`).
- Balances are non-negative `long`; over-cap credits reject in full.
- Every change increments gap-free `Sequence` and emits `CurrencyLedgerEntry` (`ICurrencyLedger` / `CurrencyLedgerBuffer`).

## 3. Loot (`Carbon.Economy.Loot`)

Tables in `loot.json` (keyed by `lootTableId`, including `water` tables and `rich_ore_vein`):
1. **Guaranteed** entries matching `[minLevel, maxLevel]`.
2. **Weighted** draws (`rolls` + `eliteExtraRolls` [1] / `bossExtraRolls` [3]) from level-eligible entries + `nothingWeight`.
3. **Gold** and **Diamonds**.

Roll path is zero-allocation (`Span<LootDrop>`) using precomputed integer lookup tables. Each table only drops items tagged with its theme or `generic`.

## 4. Gold Faucet

```
mean(level) = round(goldBase × level^0.6)                 (≥ 1 if goldBase > 0)
multiplier  = ×3 elite | ×12 boss, ×(100 + 10×distanceTier)%, ×20% if trivial
gold        = mean × multiplier × uniform(75%..125%)      (70% chance normal; 100% elite/boss)
```

Expected normal income at 120 kills/hour: L1 `slime` ~84 g/h (band 50–900) → L35 `skeleton` ~1,428 g/h (800–3,500) → L100 `demon` ~4,032 g/h (2,000–6,000).

## 5. Diamond Faucet

```
ppm(level) = diamondBasePpm × (100 + 10 × level) / 100
chance     = ppm × 5 elite | × 40 boss, ×(100 + 25×distanceTier)%, cap 50,000 ppm (5%)
trivial    = 0 (no pity)
```

- **Soft pity (`LootPityState`)**: +1 ppm per eligible kill after 10,000 dry kills; guaranteed at 30,000; resets on drop.
- Normal targets: ~0.011–0.035 diamonds/h (L1–100). Tested via 1,000,000-kill Monte Carlo in `EconomySimulationTests`.

**Diamond sinks**: the in-place revive (ADR-031, `InPlaceRevive`) and the **World chat fee** (ADR-058 D11, `ChatFee`):
each World line costs `worldFeeDiamonds` (`chat.json`, default 1), charged on the world tick only when the line is
sent. A line refused for any other reason (empty, too long, rate limit, mute) costs nothing; Nearby, Whisper and Guild
lines are free. With diamonds as rare as above, World stays for occasional announcements (trades, groups) rather than
conversation.

## 6. Crafting (`Carbon.Items.Crafting`)

Instant server-side craft on world tick (`InventoryService.Craft` → `CraftingCheckout.TryCraft`), staged atomically on `InventoryDraft`:
- **Stations**: `none` (hand), `workbench`, `forge` (or blacksmith), `stove` (or campfire), `alchemy` (Shrine Keeper NPC). Reach: 5 tiles.
- **Gates**: `unlockLevel` (and `skillLevel`).
- **Multi-output**: `outputs[0]` primary + byproducts; never consumes forge-upgraded gear.
- **Furnace** ([ADR-053](adr/ADR-053-smelting-furnace.md)): `furnace` recipes are never instant crafts. A placed furnace smelts them over time and burns fuel instead of gold (no crafting fee). The `forge` is the anvil only: it forges gear from ingots. See [smelting.md](smelting.md).

### 6.1 Smelting value (base prices, `items.json`)

Every furnace recipe smelts **1 input into 1 output**. Two rules hold, both checked by `SmeltingArbitrageTests`:

- **No arbitrage.** Buying ore and fuel at the cheapest price a trader can roll (`basePrice × 2 × (100 − variance)%`), smelting it and selling the ingot to the trader that pays most (`basePrice × buyRatio`) always loses gold.
- **Smelting never loses value.** An ingot sells for at least what its ore sells for, so a player always does better to smelt before selling. The blacksmith buys ingots at 30 %, and the ore broker buys ore at 35 %.

Fuel is counted in units; one unit costs at most 2g at base (a plank, 2g, is 1 unit; a log, 2g, is 2; coal, 3g, is 8). Higher tiers burn more units per ingot, and an ingot's base price still covers its ore plus its fuel at that dearest rate (`Smelting_IngotBasePrice_CoversOreAndFuel`).

| Tier | Ore (base) | Ingot (base) | Ore per ingot | Fuel units per ingot | Cheapest ore buy (ore broker) | Ore sells for | Ingot sells for (blacksmith) |
| :---: | :--- | :--- | :---: | :---: | ---: | ---: | ---: |
| 1 | copper ore (12) | copper ingot (14) | 1 | 1 | 20 | 4 | 4 |
| 2 | iron ore (15) | iron ingot (18) | 1 | 1 | 25 | 5 | 5 |
| 3 | iron ingot (18) | steel ingot (28) | 1 | 2 | not stocked (iron ingot) | 5 | 8 |
| 4 | silverthorn ore (27) | silverthorn ingot (32) | 1 | 2 | 45 | 9 | 9 |
| 5 | emberite ore (56) | emberite ingot (66) | 1 | 3 | not stocked (mined only) | 19 | 19 |
| 6 | starfall ore (102) | starfall ingot (120) | 1 | 4 | not stocked (mined only) | 35 | 36 |
| — | gold ore (47) | gold ingot (55) | 1 | 2 | 79 | 16 | 16 |
| fuel | wood log (2) | charcoal (5) | 1 | 1 | 3 (general store) | 0 | 1 |

## 7. Gold Sinks & Balance Simulation

| Sink | Formula / Rule (`economy.json`, `repair.json`) |
| :--- | :--- |
| **Vendor spread** | Buy 100% (`consumablePriceBands`: 100% L1–14 up to 790% L95–100); sell `floor(25%)`. |
| **Repair** | Blacksmith fee: `ceil(basePrice × 30% × rarity% × restored/max)`, min 1g (`rarity%`: 50/100/175/300/400) + materials. Player stations charge 0g ([ADR-028](adr/ADR-028-material-repair-per-item.md)). Items at 0 durability break ([ADR-035](adr/ADR-035-items-break-at-zero-durability.md)). |
| **Station fee** | `(flat + 10% outputs base value) × rarity%` (flat: hand/bench 0, stove 1, forge 2, alchemy 5; rarity%: 100/150/250/400/600). |
| **Enchanting** | `baseGoldByTier[tier] x 2.8^n` per enchant (n = enchants ever applied, growth capped x200; bases 170 → 3,000 for tiers 1–6); cleanse/reroll pay the current grown cost; plus the scroll. First enchant ≈ 1–2 h of farming, a full item 20–40 h. See [Enchanting](enchanting.md) ([ADR-052](adr/ADR-052-enchanting.md)). |
| **Guild founding** | `guild.createGold` (default 10,000) once per guild, charged on the world tick after the name and tag were accepted (`CurrencyReason.GuildCreate`, [ADR-060](adr/ADR-060-friends-guilds.md)). |
| **Death drop** | Every level (`minLevel` 1): `clamp(10% carried gold, 2×level, 30×level)` dropped in 1–5 piles (120s owner lock, 300s despawn). Diamonds never drop ([ADR-031](adr/ADR-031-player-death-state-respawn-and-gold-drop.md)). |

`EconomyBalanceSimulatorTests` (seed 2026, 20h across 25 levels) enforces net gold/h bands, **35–60% sink share** (L10+), and **inflation slope 10–40** (both land-only and with ADR-032 water creatures).

## 8. Integration & Tuning

- **Config ownership**: `GameEconomy` builds immutable `ItemRules` from `items.json` + `recipes.json` (hot-reloaded atomically on server, synced to client `SyncedItemCatalog` per ADR-014). `StarterGameCatalog` holds id constants only.
- **Persistence & Sync**: `CharacterRecord` persists `Gold`, `Diamonds`, `WalletSequence`, `DiamondPity` (`0005_character_wallet`). `WalletSync` (`0x1237`) updates client wallet; trading uses village traders (`TraderBuyBatch` / `TraderSellBatch`, ADR-025).
- **Tuning**: Edit `resources/config/*.json` (`economy`, `loot`, `items`, `recipes` hot-reload; `structures`, `monsters`, `spawning` require restart) and verify with `dotnet test tests/engine/Carbon.Economy.Tests`.

## 9. Gear Tiers & the Long Grind

Carbon is a long-grind MMORPG: a tier's gear takes a band's worth of play, and higher tiers need rare drops, not only
common materials. `GearEconomyTests` enforces the sets, stat curve, grind hours and material rules below;
`EquipmentLevelRequirementTests` enforces the required levels and `OreLadderTests` the ingot per tier.

### 9.1 Gear tiers

The kit is the best armour piece per slot (stat budget, § 9.2) plus the hardest-hitting weapon of the tier, not
necessarily one named set: the tier 5 kit wears the abyssal crown, which out-budgets the chitin warhelm, so the warhelm's
own cost (24 chitin plate, 24 emberite ingots, 30 golem cores and more) is not in the 70.0 h. Hours come from
`GearCost_HoursToObtain_MeetsGrindTargets` (§ 9.3).

| Tier | Level band | Set (style) | Key materials | Kit | Hours | Target |
| :---: | :---: | :--- | :--- | :--- | ---: | :---: |
| 1 | 1–7 | Leather | leather, boar hide, bone shard, slime core | leather set + copper sword | 4.1 | 3–6 |
| 2 | 8–19 | Iron | iron ingot, wolf fang, slime core | iron set + iron sword | 4.0 | 3–6 |
| 3 | 20–34 | Crystal (arcane) | mana crystal, silk thread, moth dust, golem core, rough gem | crystal crown, robe, leggings, treads + crystal staff | 18.0 | 15–30 |
| 4 | 35–54 | Wildhide (light: HP over DEF) | lurker hide, shade pelt, boar hide, panther claw, ash essence, rough gem, silverthorn ingot | wildhide set + ember blade | 21.5 | 15–30 |
| 5 | 55–74 | Chitin Warplate (heavy: DEF) | chitin plate, heartwood, golem core, emberite ingot, rough gem, ash essence | abyssal crown + chitin cuirass, greaves, sabatons + emberite saber | 70.0 | 50–100 |
| 6 | 75–99 | Stormscale (caster: DEF, HP and high MP) | storm feather, salamander scale, harpy talon, cinder gland, demon horn, starfall ingot | stormscale set + starfall greatsword | 72.8 | 50–100 |

- Every equippable item has `requiredLevel` = its tier's level (`docs/progression.md`): 1, 8, 20, 35, 55, 75.
- Tier 4–6 metal gear is forged from its tier's ingot (silverthorn, emberite, starfall; ADR-053 ore ladder).
- Every tier 5–6 kit needs a rare drop: tier 5 golem cores (4.5 % a roll), cinder glands and a world-boss catalyst (`rootwarden_heart` in the abyssal crown); tier 6 starfall ore (rare vein) and the `matriarch_gland` and `tempest_plume` catalysts (mantle, circlet). The `stormcaller_bow` and `tempest_cleaver` take one catalyst each too ([monsters.md](monsters.md)).
- Weapons: each family (melee, bow, staff) has a tier 5 and a tier 6 weapon, each drawing on its own rare material, so a
  side weapon costs about as much grind as the kit weapon. Every tier 5 weapon out-hits a fully enchanted tier 3 weapon,
  and every tier 6 weapon a fully enchanted tier 4 one ([Enchanting](enchanting.md)).
- Accessories: 8 rings and amulets (tiers 2–6) give small DEF/HP/MP bonuses. The inventory already has two accessory
  slots. Every accessory is defined with `equipSlot: Accessory1`, and equipping one fills whichever accessory slot is free
  (`PlayerInventoryLayout`), so a build wears two.
- Stormscale is a caster set: it is made at the alchemy station (like the crystal set), even though it takes starfall
  ingots.
- Consumables: resin salve, venom draught, silk bandage and ember tonic restore HP/MP/stamina from biome materials. The
  village merchant stocks them by biome style.

### 9.2 Stat curve

Stat budget = `2 × DEF + 0.5 × (HP + MP)`. Per armour slot, the best DEF and the best HP never fall from one tier to the
next, and the best budget rises. MP is the caster sets' own stat (crystal, stormscale), so a tier need not carry it.
Accessories give distinct small bonuses, so only their best budget rises. The best weapon damage per family rises with
every tier that has one (`GearStats_IncreaseMonotonicallyByTier`). Cells show the best item, `DEF/HP/MP (budget)`.

| Slot | Tier 1 | Tier 2 | Tier 3 | Tier 4 | Tier 5 | Tier 6 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Head | Leather Cap 3/0/10 (11) | Iron Helmet 7/18/0 (23) | Crystal Crown 8/15/35 (41) | Wildhide Hood 11/30/14 (44) | Abyssal Crown 14/40/60 (78) | Stormscale Circlet 25/44/48 (96) |
| Chest | Leather Tunic 6/15/0 (19.5) | Iron Chestplate 14/40/0 (48) | Crystal Robe 15/40/55 (77.5) | Wildhide Jerkin 20/54/30 (82) | Chitin Cuirass 42/74/0 (121) | Stormscale Mantle 44/76/80 (166) |
| Legs | Leather Greaves 4/10/0 (13) | Iron Leggings 10/25/0 (32.5) | Crystal Leggings 11/26/38 (54) | Wildhide Leggings 15/40/18 (59) | Chitin Greaves 30/50/0 (85) | Stormscale Legguards 31/52/60 (118) |
| Feet | Leather Boots 3/0/0 (6) | Iron Boots 6/12/0 (18) | Crystal Treads 7/12/20 (30) | Wildhide Boots 9/24/12 (36) | Chitin Sabatons 17/30/0 (49) | Stormscale Striders 18/31/34 (68.5) |
| Accessory | — | Mothwing Pendant 0/0/24 (12) | Heartwood Charm 0/20/14 (17) | Shadeclaw Ring 6/24/0 (24) | Cinderheart Amulet 0/20/44 (32) | Stormeye Pendant 6/24/48 (48) |
| Melee (dmg) | Copper Sword 26 | Iron Sword 34 | — | Ember Blade 58 | Emberite Saber 78 | Starfall Greatsword 99 |
| Bow (dmg) | Hunting Bow 26 | Bone Bow 30 | Crystal Bow 38 | — | Heartwood Longbow 68 | Stormcaller Bow 90 |
| Staff (dmg) | — | Arcane Staff 31 | Crystal Staff 44 | — | Amberroot Staff 70 | Stormscale Scepter 93 |

### 9.3 Hours to obtain

`GearGrindModel` (in `tests/engine/Carbon.Economy.Tests`) derives the hours from the shipped configs:

1. **Farming level**: the middle of the tier's band (tier 4: 35–54 → 44). Monster tables up to 3 levels above it are
   reachable. Each table is farmed at the best level up to the farming level, so a stockpiled low-level material carries
   no gray-mob item penalty.
2. **Drop rates** (`loot.json`): guaranteed + `rolls × weight / (eligible weights + nothing)` × mean quantity, per kill.
   Normal monsters die at `designTargets.killsPerHour` (120), elites at that × `dayEliteChance` (2.4/h), bosses once per two
   lair respawns (1/h at `respawnTicks` 54,000). Veins give 2 ore each at 30 (copper), 24 (iron), 16 (silverthorn),
   12 (gold), 8 (emberite) and 2 (starfall, rare) veins an hour.
3. **Routes**: each material takes its fastest route: a drop, a recipe (fee + furnace time + ingredients), or vendor gold.
4. **Hours**: materials from one source drop together, so a source costs the hours of its slowest material; sources add
   up. Gold (station fees, vendor buys, furnace fuel) costs hours only beyond the net gold earned while farming (mean gold
   per kill of the reachable monsters × 120 × (1 − mid sink share)). Furnace time (`smeltSeconds`) counts in full.

| Tier | Farming level | Net gold/h | Gold spent | Furnace h | Slowest sources (h) | Total h |
| :---: | :---: | ---: | ---: | ---: | :--- | ---: |
| 1 | 4 | 213 | 278 | 0.0 | leviathan (slime core) 3.1, wolf 0.5, thornback boar 0.4 | 4.1 |
| 2 | 13 | 428 | 482 | 0.1 | leviathan (slime core) 2.8, wolf 1.0 | 4.0 |
| 3 | 27 | 674 | 2,343 | 0.0 | golem 11.5, orc 4.6, wraith 1.2 | 18.0 |
| 4 | 44 | 922 | 6,310 | 0.1 | wraith 10.2, orc 7.9, shade panther 0.8 | 21.5 |
| 5 | 64 | 1,058 | 24,152 | 0.7 | golem 24.8, wraith 16.6, eel 11.4, emberite veins 6.7, cinder salamander 5.5, elder rootwarden 2.1 | 70.0 |
| 6 | 87 | 1,168 | 44,970 | 1.0 | starfall veins 28.0, demon 16.0, cinder salamander 11.6, storm harpy 7.7, mire matriarch 2.1, tempest roc 2.1 | 72.8 |

Gear base prices cover their ingredients (`Recipes_NeverDestroyBaseValue`), so blacksmith repair fees grow with the
grind. Player stations repair with materials and no gold (ADR-028).

### 9.4 Material uses

Every resource a loot table drops feeds at least two recipes and sells to a village trader
(`Loot_EveryDroppedResource_HasTwoRecipeUses`, `Loot_EveryDroppedResource_IsSellableToATrader`). Buyback is by tag
(`traders.json` `acceptTags`), and each item has exactly one buyer. Smelter feedstock (copper ore, iron ore, crude iron)
and fuel (coal) are the exception: ADR-053 keeps raw ore out of gear and fuel out of every recipe, so their use is the
furnace. Enchanting scrolls are spent by the enchanter ([ADR-052](adr/ADR-052-enchanting.md)), not by recipes. Plant fibre and stone chunk (1 gold) sell for under one coin a unit.

| Material | Tier | Base | Dropped by | Buyer (ratio) | Recipe uses |
| :--- | :---: | ---: | :--- | :--- | :--- |
| `amber_sap` | 2 | 40 | elder_rootwarden, moss_warden | general (30 %) | `cleansing_scroll`, `resin_salve`, `heartwood_charm`, `heartwood_longbow`, `amberroot_staff` |
| `arcane_dust` | 1 | 12 | bloom_moth, jelly, slime_king, storm_harpy, wraith | scroll_merchant (35 %) | `enchant_scroll_minor`, `enchant_scroll_greater`, `enchant_scroll_ancient`, `cleansing_scroll`, `reroll_scroll` |
| `ash_essence` | 3 | 70 | wraith | merchant (35 %) | `ember_blade`, `abyssal_crown`, `enchant_scroll_ancient`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots`, `chitin_warhelm`, `chitin_cuirass`, `chitin_greaves`, `chitin_sabatons`, `heartwood_longbow`, `amberroot_staff`, `stormscale_scepter` |
| `beast_pelt` | 1 | 8 | orc, orc_warlord, wolf | merchant (35 %) | `leather`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots` |
| `blood_vial` | 3 | 25 | blood_monster | merchant (35 %) | `greater_health_potion`, `blood_amulet` |
| `boar_hide` | 1 | 8 | thornback_boar | merchant (35 %) | `leather_cap`, `leather_tunic`, `leather_greaves`, `leather_boots`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots` |
| `boar_tusk` | 1 | 10 | thornback_boar | merchant (35 %) | `tuskbone_ring`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots` |
| `bone` | 0 | 4 | death_knight, skeleton | merchant (35 %) | `bone_bow`, `process_bones`, `shaman_staff` |
| `bone_dust` | 0 | 4 | death_knight, skeleton | merchant (35 %) | `small_health_potion`, `mana_tonic` |
| `bone_shard` | 1 | 5 | death_knight, skeleton | merchant (35 %) | `hunting_bow`, `leather_cap`, `leather_tunic`, `leather_greaves`, `leather_boots`, `tuskbone_ring` |
| `chitin_plate` | 2 | 14 | dune_scorpion | merchant (35 %) | `carapace_signet`, `chitin_warhelm`, `chitin_cuirass`, `chitin_greaves`, `chitin_sabatons`, `chitin_war_axe` |
| `cinder_gland` | 4 | 85 | cinder_salamander | merchant (35 %) | `enchant_scroll_ancient`, `ember_tonic`, `cinderheart_amulet`, `stormscale_circlet`, `stormscale_mantle`, `stormscale_legguards`, `stormscale_striders`, `emberite_saber`, `starfall_greatsword`, `stormcaller_bow`, `stormscale_scepter` |
| `cleansing_scroll` | 2 | 120 | orc_warlord | scroll_merchant (35 %) | enchanter |
| `coal` | 0 | 3 | cinder_salamander, demon, rich_ore_vein | ore_broker (35 %) | furnace |
| `copper_ore` | 1 | 12 | rich_ore_vein | ore_broker (35 %) | `copper_ingot` |
| `crude_iron` | 1 | 7 | orc, orc_warlord | merchant (35 %) | `smelt_crude_iron` |
| `demon_ember` | 4 | 60 | crimson_overlord, demon | merchant (35 %) | `demon_cleaver`, `cinderheart_amulet`, `emberite_saber`, `starfall_greatsword`, `tempest_cleaver` |
| `demon_horn` | 4 | 90 | crimson_overlord, demon | merchant (35 %) | `ember_blade`, `demon_cleaver`, `abyssal_crown`, `enchant_scroll_ancient`, `stormeye_pendant`, `stormscale_circlet`, `stormscale_mantle`, `stormscale_legguards`, `stormscale_striders`, `starfall_greatsword`, `tempest_cleaver`, `stormcaller_bow`, `stormscale_scepter` |
| `ectoplasm` | 2 | 10 | jelly, wraith | merchant (35 %) | `crystal_robe`, `crystal_staff`, `enchant_scroll_greater`, `crystal_leggings`, `crystal_treads` |
| `ember_shard` | 3 | 30 | cinder_salamander, demon | merchant (35 %) | `ember_blade`, `abyssal_crown`, `ember_tonic` |
| `enchant_scroll_ancient` | 4 | 2500 | crimson_overlord, glacial_titan, leviathan | scroll_merchant (35 %) | enchanter |
| `enchant_scroll_greater` | 3 | 700 | crimson_overlord, glacial_titan, leviathan | scroll_merchant (35 %) | enchanter |
| `enchant_scroll_minor` | 1 | 80 | orc_warlord, slime_king | scroll_merchant (35 %) | enchanter |
| `forge_ward_scroll` | 2 | 90 | crimson_overlord, elder_rootwarden, glacial_titan, leviathan, mire_matriarch, orc_warlord, slime_king, tempest_roc | blacksmith (30 %) | `iron_chestplate`, `blessed_forge_scroll`, `starfall_greatsword`, `tempest_cleaver` |
| `harpy_talon` | 4 | 85 | storm_harpy, tempest_roc | merchant (35 %) | `enchant_scroll_greater`, `enchant_scroll_ancient`, `stormeye_pendant`, `stormscale_circlet`, `stormscale_mantle`, `stormscale_legguards`, `stormscale_striders`, `tempest_cleaver`, `stormcaller_bow` |
| `heartwood` | 2 | 18 | elder_rootwarden, moss_warden | general (30 %) | `resin_salve`, `heartwood_charm`, `chitin_warhelm`, `chitin_cuirass`, `chitin_greaves`, `chitin_sabatons`, `emberite_saber`, `chitin_war_axe`, `heartwood_longbow`, `amberroot_staff`, `stormcaller_bow` |
| `iron_ore` | 1 | 15 | golem, rich_ore_vein | ore_broker (35 %) | `iron_ingot` |
| `leather` | 1 | 10 | eel, leviathan, thornback_boar | merchant (35 %) | `leather_cap`, `leather_tunic`, `leather_greaves`, `leather_boots`, `iron_sword`, `iron_helmet`, `iron_chestplate`, `iron_leggings`, `iron_boots`, `orc_war_helm`, `silverthorn_pickaxe`, `emberite_pickaxe`, `crystal_treads` |
| `lurker_hide` | 2 | 14 | bog_lurker, mire_matriarch | merchant (35 %) | `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots` |
| `mana_crystal` | 2 | 20 | crab, glacial_titan, jelly, leviathan, piranha_slime, rich_ore_vein, wraith | ore_broker (35 %) | `crystal_bow`, `crystal_pickaxe`, `arcane_pie`, `mana_tonic`, `abyssal_crown`, `crystal_crown`, `crystal_robe`, `arcane_staff`, `crystal_staff`, `shaman_staff`, `blessed_forge_scroll`, `crystal_hammer`, `arcane_dust`, `crystal_leggings`, `crystal_treads`, `amberroot_staff` |
| `matriarch_gland` | 5 | 400 | mire_matriarch | merchant (35 %) | `enchant_scroll_ancient`, `stormscale_mantle` |
| `moth_dust` | 1 | 7 | bloom_moth | merchant (35 %) | `enchant_scroll_minor`, `silk_bandage`, `mothwing_pendant`, `crystal_leggings`, `crystal_treads` |
| `orc_tusk` | 2 | 15 | orc, orc_warlord | merchant (35 %) | `orc_war_helm`, `shaman_staff` |
| `panther_claw` | 3 | 32 | shade_panther | merchant (35 %) | `shadeclaw_ring`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots`, `heartwood_longbow` |
| `plant_fiber` | 0 | 1 | slime | general (30 %) | `rope`, `cloth`, `wood_sword` |
| `rootwarden_heart` | 5 | 400 | elder_rootwarden | general (30 %) | `abyssal_crown`, `stormcaller_bow` |
| `rope` | 0 | 4 | skeleton | general (30 %) | `wood_axe`, `stone_pickaxe`, `hunting_bow`, `bone_bow`, `leather_boots`, `crystal_bow`, `wood_pickaxe`, `stone_axe`, `wood_hammer` |
| `rough_gem` | 3 | 150 | blood_monster, bloom_moth, bog_lurker, cinder_salamander, crab, crimson_overlord, death_knight, demon, dune_scorpion, eel, elder_rootwarden, glacial_titan, golem, jelly, leviathan, mire_matriarch, moss_warden, orc, orc_warlord, piranha_slime, rich_ore_vein, shade_panther, skeleton, slime, slime_king, storm_harpy, tempest_roc, wraith | ore_broker (35 %) | `blood_amulet`, `abyssal_crown`, `crystal_crown`, `crystal_robe`, `crystal_staff`, `enchant_scroll_greater`, `reroll_scroll`, `carapace_signet`, `cinderheart_amulet`, `stormeye_pendant`, `crystal_leggings`, `crystal_treads`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots`, `chitin_warhelm`, `chitin_cuirass`, `chitin_greaves`, `chitin_sabatons`, `stormscale_circlet`, `stormscale_mantle`, `stormscale_legguards`, `stormscale_striders`, `chitin_war_axe`, `heartwood_longbow`, `amberroot_staff`, `stormscale_scepter` |
| `salamander_scale` | 4 | 50 | cinder_salamander | merchant (35 %) | `stormscale_circlet`, `stormscale_mantle`, `stormscale_legguards`, `stormscale_striders`, `emberite_saber`, `stormscale_scepter` |
| `scorpion_venom` | 2 | 24 | dune_scorpion | merchant (35 %) | `reroll_scroll`, `venom_draught`, `venomfang_ring`, `chitin_warhelm`, `chitin_cuirass`, `chitin_greaves`, `chitin_sabatons`, `chitin_war_axe` |
| `shade_pelt` | 3 | 24 | shade_panther | merchant (35 %) | `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots` |
| `silk_thread` | 1 | 10 | bloom_moth | merchant (35 %) | `crystal_crown`, `crystal_robe`, `enchant_scroll_minor`, `silk_bandage`, `mothwing_pendant`, `crystal_leggings`, `crystal_treads`, `heartwood_longbow` |
| `slime_core` | 2 | 60 | crab, eel, glacial_titan, jelly, leviathan, piranha_slime, slime, slime_king | merchant (35 %) | `leather_cap`, `leather_tunic`, `leather_greaves`, `leather_boots`, `iron_helmet`, `iron_chestplate`, `iron_leggings`, `iron_boots`, `greater_health_potion`, `slime_ring` |
| `slime_gel` | 0 | 3 | piranha_slime, slime, slime_king | merchant (35 %) | `slime_jelly_preserve`, `small_health_potion` |
| `stone_chunk` | 0 | 1 | crab, golem | ore_broker (35 %) | `stone_brick`, `stone_pickaxe`, `stone_axe` |
| `stone_core` | 2 | 55 | golem | merchant (35 %) | `abyssal_crown`, `crystal_crown`, `crystal_robe`, `crystal_staff`, `crystal_hammer`, `carapace_signet`, `crystal_leggings`, `crystal_treads`, `chitin_warhelm`, `chitin_cuirass`, `chitin_greaves`, `chitin_sabatons`, `chitin_war_axe` |
| `storm_feather` | 4 | 40 | storm_harpy, tempest_roc | merchant (35 %) | `enchant_scroll_greater`, `stormeye_pendant`, `stormscale_circlet`, `stormscale_mantle`, `stormscale_legguards`, `stormscale_striders`, `tempest_cleaver`, `stormcaller_bow` |
| `swamp_toxin` | 2 | 22 | bog_lurker, mire_matriarch | merchant (35 %) | `venom_draught`, `shadeclaw_ring`, `wildhide_hood`, `wildhide_jerkin`, `wildhide_leggings`, `wildhide_boots` |
| `tempest_plume` | 5 | 420 | tempest_roc | merchant (35 %) | `enchant_scroll_ancient`, `stormscale_circlet`, `tempest_cleaver` |
| `wolf_fang` | 1 | 12 | wolf | merchant (35 %) | `hunting_bow`, `bone_bow`, `iron_helmet`, `iron_chestplate`, `iron_leggings`, `iron_boots`, `venomfang_ring` |
| `wolf_pelt` | 1 | 9 | wolf | merchant (35 %) | `leather_boots`, `wolf_leather` |
