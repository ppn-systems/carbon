# Carbon Economy Model

Server-authoritative currencies, loot, crafting, and gold sinks. Tuning lives in `resources/config/{items,loot,recipes,economy,crafting_fees,repair}.json` and is verified by `tests/engine/Carbon.Economy.Tests` and [`tools/balance-sim`](../balance/README.md).
Code: `engine/Carbon.Economy` (wallet, loot, vendor, fees), `engine/Carbon.Items` (catalog, recipes, atomic crafting).
Loading (`GameEconomy.Load`): `items`, `recipes`, `economy`, `crafting_fees`, `loot`, `enhancement` and `repair` must be there, and a missing one is refused by its file name. The shipped copy stands in for `enchantments`, `lucky_wheel`, `item_sets` and `gems`; any other table is left out of the economy. The server asks for more of them at start.

## 1. Core Invariants

1. **Faucets vs. sinks**: Monster gold, vendor sales, and Diamonds are balanced by vendor spread, consumable upkeep, repair fees, station fees, forging, enchanting, and death drops, targeting **35–60% sink share** from stage 10+.
2. **Sub-linear income**: Monster gold grows as `level^0.6`; gear prices and repair/fee sinks scale by tier.
3. **No arbitrage**: Vendors sell at `100%` (consumables scale up to `790%` by stage band) and buy back at `floor(25%)` (specialist traders 30–35%). Crafting never destroys base value (`outputs >= ingredients`).
4. **Overlevel penalty**: Monsters > 8 stages below the attacker are *trivial* (20% gold, 0 Diamonds, no pity progress); item drop rates decay past `graceGap: 6` (`-12%/level` down to `3%` floor).
5. **Deterministic & server-authoritative**: Rolls use `DeterministicRandom` seeded with the server-only epoch subkey ([ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)).
6. **Atomic mutations**: Wallet, vendor, and craft operations commit all-or-nothing on the world tick thread ([ADR-017](../adr/ADR-017-tick-queued-world-commands.md)).

## 2. Currencies (`Carbon.Economy.Currency`)

Stored in `Wallet` (not inventory slots): **Gold** (cap `2,000,000,000`) and **Diamond** (cap `1,000,000`).
- Balances are non-negative `long`; over-cap credits reject in full.
- While a mail, auction house or guild vault request waits for its commit, the wallet reserves room for the gold the
  request may bring in or give back, and credits see only the rest.
- Every change increments gap-free `Sequence`, emits `CurrencyLedgerEntry`, and syncs via `WalletChangedEvent` (`0x4881`).

## 3. Loot, Gold & Diamond Faucets (`Carbon.Economy.Loot`)

Tables in `loot.json` (keyed by `lootTableId`, themed + `generic` tags only) roll on zero-allocation `Span<LootDrop>`.
A table's `maxLevel` is the last level for which the income estimate (`HunterIncome.GoldPerHour`) counts
it, not where the drop ends: a species without an upper end rolls its table at every level.

Everything thrown to the ground (kills and their bonus rolls, defence rewards, treasure, maps, festival tokens, death gold and a stack thrown out of a bag) lies only where one could step from the place it is thrown from; otherwise it lies at that place.

1. **Guaranteed** entries matching `[minLevel, maxLevel]`.
2. **Weighted** draws (`rolls` + `eliteExtraRolls` [1] / `bossExtraRolls` [3] + rank bonus rolls) against eligible entries + `nothingWeight`.
3. **Gold**:
   ```
   mean(level) = round(goldBase × level^0.6)                 (≥ 1 if goldBase > 0)
   multiplier  = ×3 elite | ×12 boss, ×(100 + 10×distanceTier)%, ×20% if trivial
   gold        = mean × multiplier × uniform(75%..125%)      (70% chance normal; 100% elite/boss)
   ```
   In a [party](../social/party.md), monster gold is split at pickup among the members near the pile.
4. **Diamonds**:
   ```
   ppm(level) = diamondBasePpm × (100 + 10 × level) / 100
   chance     = ppm × 5 elite | × 40 boss, ×(100 + 25×distanceTier)%, cap 50,000 ppm (5%), 0 if trivial
   ```
   - **Soft pity (`LootPityState`)**: `+1 ppm` per eligible kill after `10,000` dry kills; guaranteed at `30,000`.
   - **Diamond sinks**: In-place revive ([ADR-031](../adr/ADR-031-player-death-state-respawn-and-gold-drop.md)), World chat fee (`1` Diamond per sent line, [ADR-058](../adr/ADR-058-chat.md)), Skill Tome Shop (`scroll_merchant`, including `marrow_cleansing_elixir` at `25` Diamonds via `diamondPrice`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)), and instant timed skill training completion (`SkillTrainingOp.SkipWithDiamonds`, [ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md)).

**Fishing** is a second source of food and a small one of gold: fish come out of the water, not from a loot table, and selling them stays under half of hunting gold from the stage where a hero can come by the rod ([fishing.md](../world/fishing.md), [ADR-083](../adr/ADR-083-fishing.md)).

**Treasure maps** pay gold, materials and sometimes a scroll once per map, worth about 30 minutes of hunting of the same tier ([treasure.md](../world/treasure.md), [ADR-088](../adr/ADR-088-treasure-maps.md)).

**The scheduled world boss** pays each qualified character once per turn, worth about 15 minutes of hunting at their level ([world-boss.md](world-boss.md), [ADR-102](../adr/ADR-102-scheduled-world-boss.md)).

**Party rifts** pay each member gold for a cleared run, about 20 minutes of hunting at the tier's level (20% more with five minutes left), at most five times a UTC day; monsters inside pay nothing ([rifts.md](rifts.md), [ADR-106](../adr/ADR-106-party-rifts.md)).

### Boss signature items

Each of the ten bosses has one piece of its own: a sword, an axe, a bow, a staff or an accessory. None is armour or sold by a vendor.

| Boss | Piece | Tier | Trophy |
| :--- | :--- | ---: | :--- |
| `gnoll_warchief` | `warchief_fang_talisman` (accessory) | 4 | `warchief_banner` |
| `tidecaller_hydra` | `hydra_scale_pendant` (accessory) | 4 | `hydra_fang` |
| `sun_scarab_pharaoh` | `sun_scarab_brooch` (accessory) | 4 | `pharaoh_ankh` |
| `elder_rootwarden` | `rootwarden_seed_charm` (accessory) | 5 | `rootwarden_heart` |
| `mire_matriarch` | `matriarch_venom_locket` (accessory) | 5 | `matriarch_gland` |
| `glacial_titan` | `titan_frost_signet` (accessory) | 5 | `frost_heart` |
| `crypt_warden` | `warden_grave_axe` (axe) | 5 | `warden_sigil` |
| `crimson_overlord` | `overlord_bloodblade` (sword) | 6 | `overlord_horn` |
| `tempest_roc` | `roc_galeforce_bow` (bow) | 6 | `tempest_plume` |
| `abyss_leviathan` | `leviathan_tide_staff` (staff) | 6 | `leviathan_scale` |

A piece comes three ways. Its chances are server-only:

- **The boss itself**: its own chance per kill (`signature` in `loot.json`, 2 %), rolled once, never again by a bonus roll of the same kill.
- **Crafting**: ten of the boss's trophy plus materials of the tier.
- **The scheduled world boss**: each qualified character rolls the piece of that species (`signatureChance` in `world_boss.json`, 1 %). Its expected value is paid for out of the share.

A piece is at most 5 % stronger than the best crafted one of its tier and kind, and leans on a stat that one lacks: the weapons add attack speed; the accessories add mana (tier 4) or defence (tier 5). [`balance-report.md`](../balance/balance-report.md) lists the expected kills for each piece and its strength.

## 4. Crafting & Smelting (`Carbon.Items.Crafting`)

Instant server-side craft on the world tick (`BagCraft.CraftLocked` → `CraftingCheckout.TryCraft`):
- **Stations**: `none` (hand), `workbench`, `forge` (anvil / blacksmith), `stove` (or campfire), `alchemy` (Alchemy Bench / Shrine Keeper; the client names the station after the bench and adds the keeper only where a brew is blocked). Reach: 5 tiles, with no rock, wall, door or step in height between ([ADR-174](../adr/ADR-174-what-the-hand-reaches.md)).
- **At a station**: the interact key beside a workbench, stove, campfire, cooking pot or alchemy bench opens the crafting window on that station's recipes alone, with a button back to all of them. The crafting, forge and repair windows of one place share a switch left of their close cross: an anvil or master blacksmith serves all three, a workbench crafting and repair.
- **Where the repair key opens**: a workbench or anvil in reach (free) comes before a master blacksmith; with both, the window chooses between them, and with neither it says where one can repair.
- **No player level lock ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md))**: Any player with the station, materials, and fee can craft and equip any tier; `unlockLevel` / `requiredLevel` serve solely as tier-band metadata.
- **Multi-output**: `outputs[0]` primary + optional byproducts.
- **Plain goods only**: ingredients, fees and materials are counted and taken from plain slots, those without a forge level, enchantment, gem or identity of their own (`ItemSlot.IsPlain`). The order of the slots does not matter.
- **Nearby chests ([ADR-123](../adr/ADR-123-craft-from-nearby-chests.md))**: the bag pays first, then wooden chests within 8 tiles that the player may open, or within 16 tiles of the station for a chest in a Storeroom; only plain stacks, never a crypt, village, faction or guild chest, or one another player has open. Nothing is taken while the bag is locked or the output does not fit. The crafting window shows `bag + storage`, and pressing Make asks the server, which counts both and says why it refuses.
- **Quick stack**: the bag window's button moves bag stacks (not the hotbar, not favourites) into chests in reach that already hold that item.
- **Furnace ([ADR-053](../adr/ADR-053-smelting-furnace.md))**: `furnace` recipes smelt `1 → 1` over time using fuel units instead of gold fees ([smelting.md](smelting.md)). `SmeltingArbitrageTests` guarantees no trader buy→smelt→sell arbitrage while keeping ingot sell value ≥ ore sell value:

| Tier | Ore (base) | Ingot (base) | Fuel units | Cheapest ore buy | Ore sell | Ingot sell |
| :---: | :--- | :--- | :---: | ---: | ---: | ---: |
| 1 | copper ore (12) | copper ingot (14) | 1 | 20 | 4 | 4 |
| 2 | iron ore (15) | iron ingot (18) | 1 | 25 | 5 | 5 |
| 3 | iron ingot (18) | steel ingot (28) | 2 | — (iron ingot) | 5 | 8 |
| 4 | silverthorn ore (27) | silverthorn ingot (32) | 2 | 45 | 9 | 9 |
| 5 | emberite ore (56) | emberite ingot (66) | 3 | mined only | 19 | 19 |
| 6 | starfall ore (102) | starfall ingot (120) | 4 | mined only | 35 | 36 |
| — | gold ore (47) | gold ingot (55) | 2 | 79 | 16 | 16 |
| fuel | wood log (2) | charcoal (5) | 1 | 3 | 0 | 1 |

**Daily bounties** ([ADR-077](../adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md)) pay the gold, Diamonds or lucky tickets of a contract's rank. A contract has no deadline: an accepted or unclaimed one holds the board on its day until it is collected or given up. A rank names a strength by the species' starting level (Wood ≤ 6, Bronze ≤ 12, Iron 6–20, Silver 12–30, Gold ≥ 18, Platinum ≥ 24), cavern species included. A claim pays at most `bounty.goldPerStage` × the claimer's stage in gold (`economy.json`), and the board shows the capped amount. With no room in the wallet for the gold or the Diamonds the claim is refused and nothing changes. Accept, abandon and claim run on the world tick; a dead character's are refused, and the board says why it refused. The lucky wheel is held to its stake, the capped gold a ticket replaces, from stage 35 up; below, its prizes do not scale with the stage and a rare spin is luck, not an income. A Mythril contract names one boss of level 35 or more with a lair on land, one kill; with no such boss, an elite of that level.

The quest chain is a one-time faucet, about three hours of hunting over the first 25 quests and fifteen over the 30 after them (`quests.json`, `CurrencyReason.Quest`, [quests.md](quests.md)).

Seasonal event tokens are a separate, non-gold currency: they drop from same-stage kills during an event and buy only festival goods, none of which an NPC buys ([seasons.md](../social/seasons.md)).

## 5. Gold Sinks

| Sink | Formula / Rule (`economy.json`, `crafting_fees.json`, `repair.json`) |
| :--- | :--- |
| **Vendor spread** | Buy `100%` (`consumablePriceBands`: `100%` L1–9, `135%` L10–14, `160%` L15–19, `210%` L20–24 → `790%` L95–100); sell `floor(25%)` (traders 30–35%). A trader picks the band by the stage of the buyer's Power (stage 100 and up pays the last), for the quote and the purchase alike. |
| **Repair** | Blacksmith: `ceil(basePrice × 30% × rarity% × restored/max)`; player stations cost `0g` + `tier%` materials ([ADR-028](../adr/ADR-028-material-repair-per-item.md)). Weapon combat wear scales by item tier (`repair.json:weaponStrikeWearByTier`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)). Zero durability breaks items ([ADR-035](../adr/ADR-035-items-break-at-zero-durability.md)). Nothing mends by itself except a Renewal Weave line ([enchanting.md](enchanting.md)). |
| **Station fee** | `(flat + 10% outputs base value) × rarity%` (flat: hand/bench 0, stove 1, forge 2, alchemy 5; `rarity%`: 100/150/250/400/600). Tuned in `crafting_fees.json`, which clients receive so the crafting window shows the fee ([ADR-115](../adr/ADR-115-synced-crafting-fees.md)). |
| **Forge (`+1..+10`)** | `levelGold × tierMultiplier` + tier ingot + `+7..+10` rare catalyst ([enhancement.md](enhancement.md), [ADR-024](../adr/ADR-024-forge-enhancement-outcomes.md)). |
| **Enchanting** | `baseGoldByTier[tier] × 2.8^n` (cap `×200`, bases `530..3,000`) + scroll ([enchanting.md](enchanting.md), [ADR-052](../adr/ADR-052-enchanting.md), [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)). |
| **Wandering trader** | Rare wares at 2–3 times the list price, gold only, never bought back; a village is visited 15% of each 2 h window ([villages-and-traders.md](../world/villages-and-traders.md), [ADR-089](../adr/ADR-089-wandering-trader.md)). |
| **Guild founding** | `guild.createGold` (`10,000g`) charged once on creation ([ADR-060](../adr/ADR-060-friends-guilds.md)). |
| **Gem sockets** | Insert and removal fees by item tier ([gem-sockets.md](gem-sockets.md), [ADR-093](../adr/ADR-093-gem-sockets.md)), ledgered as `CurrencyReason.Socketing`. |
| **Guild donations** | `guild.vaultLevels` (`10,000` / `25,000` / `60,000` / `150,000g` more per level, `245,000g` to level 5). Donated gold is destroyed and ledgered as `CurrencyReason.GuildDonation`; levels buy vault slots only ([ADR-085](../adr/ADR-085-guild-vault-and-levels.md), [social](../social/social.md#guild-vault-and-levels)). |
| **Auction house** | Listing fee `auction.feePercent` (2%, at least `minFee`), never refunded, and `taxPercent` (5%) of every sale, both destroyed. Gold paid by a buyer otherwise moves to the seller through the claim box ([auction house](../social/auction-house.md), [ADR-086](../adr/ADR-086-auction-house.md)). |
| **Mail postage** | `mail.postage` (20) + `postagePerItem` (30) a stack + `goldPercent` (2%) of the attached gold, destroyed and ledgered as `CurrencyReason.MailPostage`; the attached gold moves to the recipient ([mail](../social/mail.md), [ADR-110](../adr/ADR-110-mail.md)). |
| **Death drop** | `clamp(10% carried gold, 2×level, 30×level)` in 1–5 piles (`120s` owner lock, `300s` despawn); Diamonds never drop ([ADR-031](../adr/ADR-031-player-death-state-respawn-and-gold-drop.md)). The death screen says how much gold dropped and how long it lasts; after respawn the client tracks the spot until the player is within 3 tiles or the time runs out ([ADR-122](../adr/ADR-122-way-finding-death-loot-and-party-pings.md)). |

**Mounts** ([mounts.md](../world/mounts.md)): the horse is a 5,000 gold sink at the General Trader (sells back for 1,250); the wolf and stag recipes consume wolf pelts, steel and silverthorn ingots, leather, rope, heartwood and rootwarden hearts.

## 6. Gear Tiers, Stat Curve & Grind Targets

`GearEconomyTests` (`GearGrindModel`) enforces monotonic tier budgets (`2 × DEF + 0.5 × (HP + MP)`), rare catalysts on Tiers 5–6, and kit farming hours:

| Tier | Ref stages | Set (style) | Key materials | Kit | Model h | Target |
| :---: | :---: | :--- | :--- | :--- | ---: | :---: |
| 1 | 1–7 | Leather | leather, boar hide, bone shard, slime core | leather set + copper sword | 4.0 | 3–6 h |
| 2 | 8–19 | Iron | iron ingot, wolf fang, slime core, copper ingot | iron set + iron sword | 4.4 | 3–6 h |
| 3 | 20–34 | Crystal (arcane) | mana crystal, silk thread, moth dust, stone core, rough gem | crystal set + crystal staff | 16.3 | 15–30 h |
| 4 | 35–54 | Wildhide (light) | lurker hide, shade pelt, panther claw, ash essence, silverthorn ingot | wildhide set + ember blade | 17.2 | 15–30 h |
| 5 | 55–74 | Chitin Warplate | chitin plate, heartwood, stone core, emberite ingot, ash essence, `rootwarden_heart` | abyssal crown + chitin 3pc + emberite saber | 50.3 | 50–100 h |
| 6 | 75+ | Stormscale (caster) | storm feather, salamander scale, harpy talon, cinder gland, demon horn, starfall ingot, `tempest_plume`, `matriarch_gland` | stormscale set + starfall greatsword | 54.3 | 50–100 h |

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

The accessory row names one crafted piece per tier. `slime_ring` (tier 2, 2/14/0, 11) and `blood_amulet` (tier 4, 0/44/0, 22) are crafted side choices just below it. Every accessory gives defence, health, mana or light (`EveryShippedAccessory_GivesDefenceHealthManaOrLight`).

**Material reachability & sinks**: `Loot_EveryDroppedResource_HasTwoRecipeUses` and `Loot_EveryDroppedResource_IsSellableToATrader` verify that every dropped resource feeds at least two crafting/alchemy recipes (including late-game alchemy transmutations for capped biome reagents) and sells to a tagged village trader (`traders.json`). End-to-end lifetime material consumption is tracked in [`docs/balance/materials.csv`](../balance/materials.csv).

## 7. Lucky Wheel (`lucky_wheel.json` + server-only `lucky_wheel_odds.json`, [ADR-082](../adr/ADR-082-lucky-wheel-fortune-teller-and-multi-tier-prize-pool.md))

The **Fortune Teller** (`id: 210`, `NpcCapabilities.LuckyWheel`) in Skyhaven Sanctuary and Overworld village plazas redeems `lucky_spin_ticket` (`id: 369`, awarded from daily bounties and Boss Crypts) for server-authoritative rolls (`0x60E0`/`0x60E1`, `GameplayDomain.LuckyWheel`) across a 16-wedge multi-tier prize pool (`TotalWeight = 10,000`). Only the visual wedge layout (`lucky_wheel.json`) syncs to clients; roll weights live exclusively in server-only `lucky_wheel_odds.json`:
- **Spin modes**: `1×` (`1` ticket) and `10×` (`10` tickets). Pre-roll capacity checks verify `freeBagSlots >= spinCount` (after ticket deduction) and wallet headroom (`MaxGoldPerSpin × spinCount`, `MaxDiamondsPerSpin × spinCount`) before drawing entropy so every possible roll fits atomically with zero reroll bias.
- **Server prize distribution**: Uncommon (`49.0%`: `greater_health_potion ×4`, `1,000` Gold pouches, `dungeon_ward_elixir ×2`, `forge_ward_scroll ×2`, `enchant_scroll_minor ×2`), Rare (`32.0%`: `ember_tonic ×2`, `rough_gem ×3`, `cleansing_scroll ×2`, `reroll_scroll ×2`, `blessed_forge_scroll ×2`), Epic (`14.5%`: `enchant_scroll_greater ×1`, `emberite_ingot ×3`, `30` Diamond caches, `marrow_cleansing_elixir ×1`), and Legendary Jackpots (`4.5%`: `starfall_ingot ×3` and `enchant_scroll_ancient ×1`).

## 8. Keeping Materials (client only)

- **Favourites:** `Alt`+click an item in the bag to mark it with a star, saved per character on the client. Adding materials to the trade basket and storing matching items in a chest skip favourites; dropping, destroying or selling one by hand asks first.
- **Pinned recipes:** pin up to 3 recipes in the crafting window to follow materials and fee under the quest tracker, with one notice when a recipe becomes craftable.
- **Sources:** item tooltips and missing-material rows say where each raw material is found, never at what rate, and every material a monster drops names one to three species; clicking a crafted ingredient opens its recipe.
