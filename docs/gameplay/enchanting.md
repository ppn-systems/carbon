# Enchanting

Server-authoritative per-item enchantments at a Forge Anvil or Master Blacksmith ([ADR-052](../adr/ADR-052-enchanting.md)).
Each use of the **Enchant** tab of the forge window (`[U]`) spends one Enchanting Scroll and gold and adds **exactly one**
random line with a random rank (I-V). Rules live in [`resources/config/enchantments.json`](../../resources/config/enchantments.json)
(synced to clients). Enchanting is a separate axis from [Forge enhancement](enhancement.md): small utility and
conditional lines, never another big flat multiplier.

## 1. Lines, Caps and Budgets

- **Line caps**: 3 lines, or 4 from item tier 4 (`limits.maxLinesDefault` / `maxLinesHighTier` / `highTierMinItemTier`).
- **Category budgets per item** (percent points): offense **15**, defense **15**, utility **25**. A line costs
  `value(rank) x budgetScale`. An enchant can only roll while its rank I fits the remaining budget, and a rolled rank is
  lowered until it fits, so no item ever exceeds a budget (`Enchant_NeverExceedsCategoryBudgets`).
- **No duplicates, no conflicts**: an enchant appears once per item; `incompatibleWith` pairs (banes, leech, wood/ore, the two boot speed lines)
  never share an item.
- **No player level lock ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md))**: enchanted items apply their full lines regardless of character stage (`hale_heart` and `arcane_lining` scale with the item's own tier reference stage).
- **Balance bound** (`Enchant_FullyEnchantedTierN_WeakerThanTierNPlus2`): every budget-legal line set (any rank, any
  scroll) is enumerated for every weapon. Counting every conditional line as active at once (a bane target below 25%
  HP), the worst case is Beast Bane V + Executioner V = x1.24; best sustained is Keen Edge V + Swift Hand V + Crit Focus I
  = x1.13. Every weapon stays below +25% of itself and below the weakest unenchanted tier N+2 weapon. This bounds the
  enchant axis only: Forge +10 (x1.35, [enhancement.md](enhancement.md)) is the main curve, and a +10 tier-N weapon stays
  below a +0 tier N+2 weapon.

## 2. Scrolls and Rank Odds

| Scroll | Item | Works on | I | II | III | IV | V | Sources |
| :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |
| Minor Enchanting Scroll | `enchant_scroll_minor` (260) | tier ≤ 3 | 60 | 30 | 10 | 0 | 0 | Alchemy (4 Arcane Dust, Silk Thread, 2 Moth Dust), Slime King / Orc Warlord, Scroll Merchant (1 at a time) |
| Greater Enchanting Scroll | `enchant_scroll_greater` (261) | tier ≤ 5 | 25 | 40 | 25 | 10 | 0 | Alchemy L30 (12 Arcane Dust, 3 Ectoplasm, 3 Storm Feather, Harpy Talon, 2 Rough Gem), boss drops; never sold |
| Ancient Enchanting Scroll | `enchant_scroll_ancient` (262) | any tier | 0 | 20 | 40 | 30 | 10 | Alchemy L50 (30 Arcane Dust, 4 Ash Essence, 3 Cinder Gland, 3 Harpy Talon, 2 Demon Horn, Matriarch Gland, Tempest Plume), bosses L40+ (rare); never sold |
| Cleansing Scroll | `cleansing_scroll` (263) | removes one chosen line, refunds nothing | | | | | | Alchemy (3 Arcane Dust, 2 Amber Sap), Orc Warlord, Scroll Merchant (1 at a time) |
| Reroll Scroll | `reroll_scroll` (264) | re-rolls one chosen line's rank | 30 | 35 | 25 | 10 | 0 | Alchemy (6 Arcane Dust, 2 Scorpion Venom, Rough Gem) |

**Arcane Dust** (`arcane_dust`, 259) comes from wraiths, jellies, bloom moths, storm harpies and the Slime King, from
alchemy (Mana Crystal + 2 Slime Jelly → 3), and from the Gatherer's Luck tool line.

## 3. Gold Cost — a Long-Term Grind

`gold = baseGoldByTier[tier] x 2.8^n`, where `n` = enchants ever applied to the item (growth capped at x200). The
counter survives a cleanse. A cleanse or a reroll pays the item's **current** grown cost (`serviceGoldPercent` 100),
so cleanse-and-retry loops get very expensive. Every action also spends its scroll.

Targets come from the real gold faucet (`Enchant_CostCurve_MeetsGrindTargets`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)). Gold per hour per tier band (`GameEconomy.EstimateBandKillGoldPerHour`) is the expected gold per normal kill (`loot.json` `goldBase x level^0.6`, 70% drop chance) averaged across the tier's full stage band (`1–7`, `8–19`, `20–34`, `35–54`, `55–74`, `75–100`) at `playerModel.stages` combat cadence. Hours include the cheapest scroll that reaches the tier, at its base price (Minor 80, Greater 700, Ancient 2,500). "Perfect" adds 4 rerolls and 2 cleanse + re-enchant cycles at the grown cost.

| Tier | Band | Gold/h | 1st | 2nd | 3rd | 4th | 5th | First enchant | Full item | Toward perfect |
| ---: | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1–7 | 340 | 530 | 1,484 | 4,155 | 11,635 | 32,577 | 1.8 h | 18.8 h (3 lines) | 416 h |
| 2 | 8–19 | 706 | 1,280 | 3,584 | 10,035 | 28,099 | 78,676 | 1.9 h | 21.4 h (3 lines) | 482 h |
| 3 | 20–34 | 1,085 | 1,850 | 5,180 | 14,504 | 40,611 | 113,711 | 1.8 h | 20.1 h (3 lines) | 454 h |
| 4 | 35–54 | 1,627 | 1,850 | 5,180 | 14,504 | 40,611 | 113,711 | 1.6 h | 39.9 h (4 lines) | 854 h |
| 5 | 55–74 | 2,197 | 2,400 | 6,720 | 18,816 | 52,685 | 147,517 | 1.4 h | 38.0 h (4 lines) | 819 h |
| 6 | 75–100 | 2,915 | 3,000 | 8,400 | 23,520 | 65,856 | 184,397 | 1.9 h | 38.0 h (4 lines) | 779 h |

Targets: first enchant 1–2 h, full item 20–40 h, perfecting 100+ h. Two deliberate deviations from a simple
"x3–4 base per tier":

- **Base gold follows income, not a fixed ratio.** Gold per hour rises only x1.3–4 per tier, so x3–4 bases would put
  a tier-6 first enchant near 200 h. Tier 4 pays one more line than tier 3 (x2.8 more on top), so its base equals tier
  3's while a full tier-4 item still costs twice the hours.
- **Tier 1 targets 17 h for a full item.** At 126 g/h even a Minor scroll is 0.6 h, so no base fits both "first <= 2 h"
  and "full >= 20 h".

## 4. Enchant Pool (30)

Values are per rank I..V in the effect's unit (percent unless noted). `hale_heart` and `arcane_lining` grant
`value x (itemReferenceLevel + 4)` health or mana; their `budgetScale` is set so rank V costs ~6 points like a percent line.
Summed over every worn piece, ward lines shorten a status by at most 60% (never immunity) and Second Wind adds at most
+30% stamina regeneration.

| Id | # | Category | Applies to | Effect | Values | Budget/unit | Weight | Min tier | Incompatible |
| :--- | ---: | :--- | :--- | :--- | :--- | ---: | ---: | ---: | :--- |
| `keen_edge` | 1 | offense | weapon | `weaponDamagePercent` | 2 / 3 / 4 / 5 / 6 | 1 | 100 | 1 | - |
| `swift_hand` | 2 | offense | weapon | `attackSpeedPercent` | 2 / 3 / 4 / 5 / 6 | 1 | 90 | 1 | - |
| `crit_focus` | 3 | offense | weapon | `critChancePercent` | 1 / 1.5 / 2 / 2.5 / 3 | 2 | 90 | 1 | - |
| `bleed_rune` | 4 | offense | weapon | `bleedChancePercent` | 3 / 5 / 7 / 9 / 11 | 0.5 | 60 | 2 | - |
| `life_thirst` | 5 | offense | weapon | `lifestealPercent` | 0.5 / 1 / 1.5 / 2 / 3 | 2.5 | 50 | 2 | `mana_siphon` |
| `mana_siphon` | 6 | offense | weapon | `manaOnHit` | 1 / 2 / 3 / 4 | 1.5 | 60 | 1 | `life_thirst` |
| `beast_bane` | 7 | offense | weapon | `beastBanePercent` | 4 / 6 / 8 / 10 / 12 | 0.5 | 70 | 1 | `undead_bane`, `elemental_bane` |
| `undead_bane` | 8 | offense | weapon | `undeadBanePercent` | 4 / 6 / 8 / 10 / 12 | 0.5 | 70 | 1 | `beast_bane`, `elemental_bane` |
| `elemental_bane` | 9 | offense | weapon | `elementalBanePercent` | 4 / 6 / 8 / 10 / 12 | 0.5 | 70 | 1 | `beast_bane`, `undead_bane` |
| `executioner` | 10 | offense | weapon | `executeDamagePercent` | 4 / 6 / 8 / 10 / 12 | 0.75 | 40 | 3 | - |
| `long_reach` | 11 | utility | weapon (bows, staffs) | `projectileSpeedPercent` | 5 / 8 / 11 / 14 | 0.5 | 70 | 1 | - |
| `warding` | 12 | defense | armor | `armorPercent` | 3 / 5 / 7 / 9 / 12 | 0.5 | 100 | 1 | - |
| `hale_heart` | 13 | defense | armor, accessory | `healthPerItemLevel` | 0.2 / 0.3 / 0.4 / 0.5 / 0.6 | 10 | 100 | 1 | - |
| `arcane_lining` | 14 | utility | armor, accessory | `manaPerItemLevel` | 0.3 / 0.45 / 0.6 / 0.75 / 0.9 | 6.6 | 80 | 1 | - |
| `barbed_veil` | 15 | defense | armor (Chest, Legs) | `thornsPercent` | 1 / 2 / 3 / 4 / 5 | 1.5 | 50 | 2 | - |
| `swift_boots` | 16 | utility | armor (Feet) | `moveSpeedPercent` | 3 / 5 / 7 / 10 / 13 | 0.8 | 80 | 1 | `wind_stride` |
| `poison_ward` | 17 | defense | armor, accessory | `poisonWardPercent` | 8 / 14 / 20 / 26 / 32 | 0.25 | 70 | 1 | - |
| `burn_ward` | 18 | defense | armor, accessory | `burnWardPercent` | 8 / 14 / 20 / 26 / 32 | 0.25 | 70 | 1 | - |
| `frost_ward` | 19 | defense | armor, accessory | `frostWardPercent` | 8 / 14 / 20 / 26 / 32 | 0.25 | 70 | 1 | - |
| `second_wind` | 20 | utility | armor, accessory | `staminaRegenPercent` | 3 / 5 / 7 / 9 / 12 | 0.5 | 80 | 1 | - |
| `honed_bite` | 21 | utility | tool | `harvestDamagePercent` | 4 / 7 / 10 / 13 / 16 | 0.75 | 100 | 1 | - |
| `lumberjack` | 22 | utility | tool | `floraHarvestPercent` | 6 / 9 / 12 / 15 / 20 | 0.5 | 80 | 1 | `prospector` |
| `prospector` | 23 | utility | tool | `mineralHarvestPercent` | 6 / 9 / 12 / 15 / 20 | 0.5 | 80 | 1 | `lumberjack` |
| `rich_yield` | 24 | utility | tool | `bonusYieldChancePercent` | 3 / 6 / 9 / 12 / 15 | 1 | 50 | 2 | - |
| `steady_grip` | 25 | utility | tool | `toolStaminaPercent` | 5 / 8 / 11 / 14 / 18 | 0.5 | 80 | 1 | - |
| `gatherers_luck` | 26 | utility | tool | `rareFindChancePercent` | 0.5 / 1 / 1.5 / 2 / 2.5 | 4 | 40 | 2 | - |
| `tempered_frame` | 27 | utility | anything that wears out | `durabilityLossPercent` | 8 / 16 / 24 / 32 / 40 | 0.4 | 80 | 1 | - |
| `renewal_weave` | 28 | utility | anything that wears out | `selfRepairPerMinute` | 1 / 1.5 / 2 | 4 | 30 | 2 | - |
| `lightweight` | 29 | utility | any | `staminaCostPercent` | 2 / 3 / 4 / 5 / 6 | 1.5 | 60 | 1 | - |
| `wind_stride` | 30 | utility | armor (Feet) | `moveSpeedPercent` | 4 / 7 / 10 / 14 / 18 | 1 | 55 | 2 | `swift_boots` |

An enchant only rolls where its effect can work (`EnchantmentCatalog.FitsItem`): the two durability effects need an item that wears out, so no accessory takes them.

Where each effect lands: weapon damage and harvest power in `ToolUsagePolicy`; crit, attack speed, move speed, armor,
health and mana in `CharacterStatCalculator`; durability loss in `DurabilityWear`; bane, executioner, lifesteal, mana on
hit and the bleed proc on basic weapon hits (melee swings and weapon shots, not skills) in `EnchantStrikeHooks`; reflect
on physical hits taken (never finishes a monster; shares under a point add up until whole points are reflected), and
lifesteal counts only the health a hit took; ward durations in `MonsterHitStatuses.OnMonsterHit`; stamina regen
and swing cost in `StaminaService`; extra drop and Arcane Dust find in `PropYield`; Renewal Weave once a
minute on worn and held gear.

## 5. Server & Desktop Flow

1. Client sends `EnchantItemRequest` (`0x40B8`: slot, expected item, action, scroll, line), queued via ADR-017.
2. `Enchanter.TryApply` checks forge reach, item kind, scroll grade vs tier, line cap, pool, scroll and gold before
   spending; then takes the gold (`CurrencyReason.Enchanting`) and the scroll and rolls on `GameplayDomain.Enchant`
   (ADR-026).
3. The server sends the changed slots (`InventorySlotChanged` with `EnchantLines` / `EnchantCount`), the stats and the
   wallet, then `EnchantItemResult` (`0x40B9`); others see the held weapon's enchant aura through `EntityEquipmentChanged` (line count and dominant category packed in `WeaponEnchantLines`, see [Forge Enhancement §4](enhancement.md#4-visuals-forge-sheen-vs-enchant-aura)).
4. The client (the forge window's Enchant tab) plays the rune effect, flashes the changed line and floats the new
   line's name; a refusal shakes the item and flashes the button red. The piece stands on a stage, the carried scrolls
   are cells and each line shows its name and its effect. The reason a scroll cannot be used stands beside the button
   and no HUD sentence is raised. Item tooltips list `Keen Edge III (+6% damage)`.
