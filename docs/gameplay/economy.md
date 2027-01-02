# Carbon Economy Model

Server-authoritative currencies, loot, crafting, and gold sinks. Tuning lives in `resources/config/{items,loot,recipes,economy,crafting_fees,repair}.json` and is verified by `tests/engine/Carbon.Economy.Tests` and [`tools/balance-sim`](../balance/README.md).
Code: `engine/Carbon.Economy` (wallet, loot, vendor, fees), `engine/Carbon.Items` (catalog, recipes, atomic crafting).
Loading (`GameEconomy.Load`): `items`, `recipes`, `economy`, `crafting_fees`, `loot`, `enhancement` and `repair` must be there, and a missing one is refused by its file name. The shipped copy stands in for `enchantments`, `lucky_wheel`, `item_sets` and `gems`; any other table is left out of the economy. The server asks for more of them at start.

## 1. Core Invariants

1. **Faucets vs. sinks**: Monster gold, vendor sales, and Diamonds are balanced by vendor spread, consumable upkeep, repair fees, station fees, forging, enchanting, and death drops. The share of income that sinks take is held inside `economy.json:designTargets.sinkShare`.
2. **Sub-linear income**: Monster gold grows slower than the level (`economy.json:gold.levelExponent`); gear prices and repair/fee sinks scale by tier.
3. **No arbitrage**: Vendors sell at the list price (`economy.json:vendor.buyMarkupPercent`; consumables cost more at higher stages, `economy.json:vendor.consumablePriceBands`) and buy back only a part of it (`economy.json:vendor.sellRatioPercent`, specialist traders `traders.json:profiles.buyRatioPercent`). Crafting never destroys base value (`outputs >= ingredients`).
4. **Overlevel penalty**: a monster more than `economy.json:gold.lowLevelGap` stages below the attacker is *trivial*. It pays gold rarely and little (`economy.json:gold.lowLevelChancePercent`, `economy.json:gold.lowLevelMultiplierPercent`), never a Diamond, and makes no pity progress. Item drops also fall off past `economy.json:itemDropLevelPenalty.graceGap`, down to a floor; bosses are exempt.
5. **Deterministic & server-authoritative**: Rolls use `DeterministicRandom` seeded with the server-only epoch subkey ([ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)).
6. **Atomic mutations**: Wallet, vendor, and craft operations commit all-or-nothing on the world tick thread ([ADR-017](../adr/ADR-017-tick-queued-world-commands.md)).

## 2. Currencies (`Carbon.Economy.Currency`)

Stored in `Wallet` (not inventory slots): **Gold** (cap `economy.json:currencies.goldCap`) and **Diamond** (cap `economy.json:currencies.diamondCap`).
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
2. **Weighted** draws (`rolls`, plus `eliteExtraRolls` or `bossExtraRolls`) against eligible entries and `nothingWeight`.
3. **Gold** (numbers in `economy.json:gold`):
   ```
   mean(level) = round(goldBase × level^levelExponent)       (≥ 1 if goldBase > 0)
   multiplier  = eliteMultiplier or bossMultiplier, × lowLevelMultiplierPercent if trivial
   gold        = mean × multiplier × a random spread of variancePercent
   ```
   A normal monster drops gold only part of the time (`dropChancePercent`), an elite or a boss always unless the kill is trivial. In a [party](../social/party.md), monster gold is split at pickup among the members near the pile.
4. **Diamonds** (numbers in `economy.json:diamond`):
   ```
   ppm(level) = diamondBasePpm × (100 + levelBonusPercentPerLevel × level) / 100
   chance     = ppm × eliteMultiplier or bossMultiplier, at most maxChancePpm, 0 if trivial
   ```
   - **Soft pity (`LootPityState`)**: after `economy.json:diamond.pity.softStartKills` dry kills the chance rises with each kill; a Diamond is certain at `economy.json:diamond.pity.hardCapKills`.
   - **Diamond sinks**: In-place revive ([ADR-031](../adr/ADR-031-player-death-state-respawn-and-gold-drop.md)), the World chat fee for each sent line ([ADR-058](../adr/ADR-058-chat.md)), the Skill Tome Shop (`scroll_merchant`, including `marrow_cleansing_elixir` via `diamondPrice`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)), and finishing a timed skill training at once (`SkillTrainingOp.SkipWithDiamonds`, [ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md)).

A bonus roll, from a monster's rank (`spawning.json:ranks`) or a Blood Moon (`spawning.json:bloodMoon.bonusLootRolls`), runs these steps again for the same kill.

**Fishing** is a second source of food and a small one of gold: fish come out of the water, not from a loot table, and selling them stays under half of hunting gold from the stage where a hero can come by the rod ([fishing.md](../world/fishing.md), [ADR-083](../adr/ADR-083-fishing.md)).

**Treasure maps** pay gold, materials and sometimes a scroll, once per map ([treasure.md](../world/treasure.md), [ADR-088](../adr/ADR-088-treasure-maps.md)).

**The scheduled world boss** pays each qualified character once per turn ([world-boss.md](world-boss.md), [ADR-102](../adr/ADR-102-scheduled-world-boss.md)).

**The challenge tower** pays gold for a floor passed for the first time, and bags on every fifth and tenth one, never again ([challenge-tower.md](challenge-tower.md), [ADR-225](../adr/ADR-225-a-tower-without-a-top.md)). What is in a bag is drawn when it is opened, from `item_bags.json` ([ADR-230](../adr/ADR-230-a-bag-to-open.md)).

**Party rifts** pay each member gold for a cleared run, a limited number of times a day; monsters inside pay nothing ([rifts.md](rifts.md), [ADR-106](../adr/ADR-106-party-rifts.md)).

### Boss signature items

Each boss has one piece of its own: a sword, an axe, a bow, a staff or an accessory (the `signature` of its table in `loot.json`). None is armour or sold by a vendor.

A piece comes three ways. Its chances are server-only:

- **The boss itself**: its own chance per kill, rolled once, never again by a bonus roll of the same kill.
- **Crafting**: the boss's trophy plus materials of the tier (`recipes.json`).
- **The scheduled world boss**: each qualified character rolls the piece of that species (`world_boss.json:signatureChance`). Its expected value is paid for out of the share.

A piece is only a little stronger than the best crafted one of its tier and kind, and leans on a stat that one lacks. [`balance-report.md`](../balance/balance-report.md) lists the expected kills for each piece and its strength.

**Village chests** ([ADR-072](../adr/ADR-072-storage-chests-and-house-furnishing.md)): each building has its own pool, chance, number of stacks and odds of forged or enchanted gear, and a share of villages has nothing outside its shrine (`village_chests.json`, server-only).

**Mines** ([mines.md](../world/mines.md)): the crypt chest and the miner's caches roll from the band of the mine's tier and distance (`treasure.json:mineBands`), so that the first lands give early materials and the last give the late ones. A motherlode (`treasure.json:motherlode`) pays each player of its crew three veins' worth of its ore at each of its four stages; with a mine in three holding one, that is about 165 gold more a visit on average at the best sale price, 5 to 15 percent over the visit without it.

## 4. Crafting & Smelting (`Carbon.Items.Crafting`)

Instant server-side craft on the world tick (`BagCraft.CraftLocked` → `CraftingCheckout.TryCraft`):
- **Stations**: `none` (hand), `workbench`, `forge` (anvil / blacksmith), `stove` (or campfire or cooking pot), `alchemy` (Alchemy Bench / Shrine Keeper; the client names the station after the bench and adds the keeper only where a brew is blocked). Reach: `InteractionReach.Station` to a built station, with no rock, wall, door or step in height between ([ADR-174](../adr/ADR-174-what-the-hand-reaches.md)); `InteractionReach.TalkPx` to a smith or keeper who serves it.
- **At a station**: the interact key beside a workbench, stove, campfire, cooking pot or alchemy bench opens the crafting window on that station's recipes alone, with a button back to all of them. The crafting, forge and repair windows of one place share a switch left of their close cross: an anvil or master blacksmith serves all three, a workbench crafting and repair.
- **Where the repair key opens**: a workbench or anvil in reach, which asks no gold, comes before a master blacksmith; with both, the window chooses between them, and with neither it says where one can repair.
- **No player level lock ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md))**: Any player with the station, materials, and fee can craft and equip any tier; a recipe names no level, and `requiredLevel` serves solely as tier-band metadata.
- **Multi-output**: `outputs[0]` primary + optional byproducts.
- **Plain goods only**: ingredients, fees and materials are counted and taken from plain slots, those without a forge level, enchantment, gem or identity of their own (`ItemSlot.IsPlain`). The order of the slots does not matter.
- **Nearby chests ([ADR-123](../adr/ADR-123-craft-from-nearby-chests.md))**: the bag pays first, then wooden chests within `NearbyChests.NearbyTiles` that the player may open, or within `NearbyChests.StoreroomTiles` of the station for a chest in a Storeroom; only plain stacks, never a crypt, village, faction or guild chest, or one another player has open. Nothing is taken while the bag is locked or the output does not fit. The crafting window shows `bag + storage`, and pressing Make asks the server, which counts both and says why it refuses.
- **Quick stack**: the bag window's button moves bag stacks (not the hotbar, not favourites) into chests in reach that already hold that item.
- **Furnace ([ADR-053](../adr/ADR-053-smelting-furnace.md))**: `furnace` recipes smelt `1 → 1` over time using fuel units instead of gold fees ([smelting.md](smelting.md)). `SmeltingArbitrageTests` guarantees no trader buy→smelt→sell arbitrage while keeping an ingot's sell value at least that of its ore.

**Daily bounties** ([ADR-077](../adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md), [ADR-224](../adr/ADR-224-a-bounty-worth-its-rank.md)): every contract pays gold, and by rolls of their own it can also pay Diamonds, lucky tickets and time off a skill in training, by the contract's rank (`BountyTierCatalog`). The whole reward is fixed by the contract's roll; an offer shows what is sure and what may come, and the claim's line names what was paid. A contract has no deadline: an accepted or unclaimed one holds the board on its day until it is collected or given up. A rank names a strength by the species' starting level (`BountyPools`), cavern species included. A claim pays at most `economy.json:bounty.goldPerStage` × the claimer's stage × the rank's factor (`bounty.goldRankFactors`) in gold, and the board shows the capped amount. The factors rise with the rank and are held where the balance simulation finds no rank above its limit over hunting. The training time counts only while a skill is in training. With no room in the wallet for the gold or the Diamonds the claim is refused and nothing changes. Accept, abandon and claim run on the world tick; a dead character's are refused, and the board says why it refused. A Mythril contract names one boss of a high level (`BountyPools`) with a lair on land, one kill; with no such boss, an elite of that level.

The quest chain is a one-time faucet (`quests.json`, `CurrencyReason.Quest`, [quests.md](quests.md)).

Seasonal event tokens are a separate, non-gold currency: they drop from same-stage kills during an event and buy only festival goods, none of which an NPC buys ([seasons.md](../social/seasons.md)).

## 5. Gold Sinks

| Sink | Formula / Rule (`economy.json`, `crafting_fees.json`, `repair.json`) |
| :--- | :--- |
| **Vendor spread** | Buy at the list price, sell for a part of it (§ 1). A trader picks the consumable band by the stage of the buyer's Power, for the quote and the purchase alike. |
| **Repair** | A blacksmith takes gold (`repair.json:blacksmithFee`) by price, rarity and damage; a player station takes materials and no gold ([ADR-028](../adr/ADR-028-material-repair-per-item.md)). Weapon combat wear scales by item tier (`repair.json:weaponStrikeWearByTier`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)). Zero durability breaks items ([ADR-035](../adr/ADR-035-items-break-at-zero-durability.md)). Nothing mends by itself except a Renewal Weave line ([enchanting.md](enchanting.md)). |
| **Station fee** | A flat fee by station plus a share of the outputs' base value, scaled by rarity (`crafting_fees.json`), which clients receive so the crafting window shows the fee ([ADR-115](../adr/ADR-115-synced-crafting-fees.md)). |
| **Forge (`+1..+10`)** | Gold by level and item tier, an ingot, and near the top a rare catalyst ([enhancement.md](enhancement.md), [ADR-024](../adr/ADR-024-forge-enhancement-outcomes.md)). |
| **Enchanting** | Gold that grows with every enchant on the item, plus a scroll ([enchanting.md](enchanting.md), [ADR-052](../adr/ADR-052-enchanting.md), [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)). |
| **Wandering trader** | Rare wares above the list price, gold only, never bought back ([villages-and-traders.md](../world/villages-and-traders.md), [ADR-089](../adr/ADR-089-wandering-trader.md)). |
| **Guild founding** | `economy.json:guild.createGold`, charged once ([ADR-060](../adr/ADR-060-friends-guilds.md)). |
| **Gem sockets** | Insert and removal fees by item tier ([gem-sockets.md](gem-sockets.md), [ADR-093](../adr/ADR-093-gem-sockets.md)), ledgered as `CurrencyReason.Socketing`. |
| **Guild donations** | Each vault level costs donated gold (`economy.json:guild.vaultLevels`). Donated gold is destroyed and ledgered as `CurrencyReason.GuildDonation`; levels buy vault slots only ([ADR-085](../adr/ADR-085-guild-vault-and-levels.md), [social](../social/social.md#guild-vault-and-levels)). |
| **Auction house** | A listing fee (`economy.json:auction.feePercent`, at least `economy.json:auction.minFee`), never refunded, and a tax on every sale (`economy.json:auction.taxPercent`), both destroyed. The rest of what a buyer pays moves to the seller through the claim box ([auction house](../social/auction-house.md), [ADR-086](../adr/ADR-086-auction-house.md)). |
| **Mail postage** | A fee per letter, per stack and on attached gold (`economy.json:mail`), destroyed and ledgered as `CurrencyReason.MailPostage`; the attached gold moves to the recipient ([mail](../social/mail.md), [ADR-110](../adr/ADR-110-mail.md)). |
| **Death drop** | A share of carried gold, held between a floor and a cap that grow with the level, in a few piles that the owner alone may take for a while (`economy.json:deathPenalty`); Diamonds never drop ([ADR-031](../adr/ADR-031-player-death-state-respawn-and-gold-drop.md)). The death screen says how much gold dropped and how long it lasts; after respawn the client tracks the spot until the player is near it or the time runs out ([ADR-122](../adr/ADR-122-way-finding-death-loot-and-party-pings.md)). |

**Mounts** ([mounts.md](../world/mounts.md)): the horse is a gold sink at the General Trader; the wolf and stag recipes consume monster materials and ingots.

## 6. Gear Tiers, Stat Curve & Grind Targets

`GearEconomyTests` (`GearGrindModel`) enforces rising tier budgets (`GearGrindModel.StatBudget`, which weighs defence above health and mana), rare catalysts on the top tiers, and the farming hours of each tier's kit. The sets, weapons and accessories and their stats are in `items.json`, their materials in `recipes.json`, and the measured hours in [the balance report](../balance/balance-report.md). Every accessory gives defence, health, mana or light (`EveryShippedAccessory_GivesDefenceHealthManaOrLight`).

**Material reachability & sinks**: `Loot_EveryDroppedResource_HasTwoRecipeUses` and `Loot_EveryDroppedResource_IsSellableToATrader` verify that every dropped resource feeds at least two crafting/alchemy recipes (including late-game alchemy transmutations for capped biome reagents) and sells to a tagged village trader (`traders.json`). End-to-end lifetime material consumption is tracked in [`docs/balance/materials.csv`](../balance/materials.csv).

## 7. Lucky Wheel (`lucky_wheel.json` + server-only `lucky_wheel_odds.json`, [ADR-082](../adr/ADR-082-lucky-wheel-fortune-teller-and-multi-tier-prize-pool.md))

The **Fortune Teller** (`NpcCapabilities.LuckyWheel`) in Skyhaven Sanctuary and Overworld village plazas takes `lucky_spin_ticket` (from daily bounties and Boss Crypts) for server-authoritative rolls (`0x60E0`/`0x60E1`, `GameplayDomain.LuckyWheel`) over a wheel of prizes. Only the visual wedge layout (`lucky_wheel.json`) syncs to clients; roll weights live only in the server's `lucky_wheel_odds.json`:
- **Spin modes**: single and multiple (`lucky_wheel.json:singleSpinCost`, `lucky_wheel.json:multiSpinCount`). Before drawing entropy the server checks free bag slots and wallet room for the largest possible prizes, so every roll fits and none is rolled again.
- **Prizes**: potions, gold, forge and enchant scrolls, gems, ingots, Diamonds and elixirs, by rarity up to a jackpot.

## 8. Keeping Materials (client only)

- **Favourites:** Alt-click an item in the bag to mark it with a star, saved per character on the client. Adding materials to the trade basket and storing matching items in a chest skip favourites; dropping, destroying or selling one by hand asks first.
- **Pinned recipes:** pin a few recipes (`CharacterMarks.MaxPins`) in the crafting window to follow materials and fee under the quest tracker, with one notice when a recipe becomes craftable.
- **Sources:** item tooltips and missing-material rows say where each raw material is found, never at what rate, and every material a monster drops names one to three species; clicking a crafted ingredient opens its recipe.
