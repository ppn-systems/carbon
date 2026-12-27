# Enchanting

Server-authoritative per-item enchantments at a Forge Anvil or Master Blacksmith ([ADR-052](../adr/ADR-052-enchanting.md)).
Each enchant on the **Enchant** tab of the forge window (`GameAction.Forge`) spends one Enchanting Scroll and gold and adds **exactly one**
random line with a random rank. Rules live in [`resources/config/enchantments.json`](../../resources/config/enchantments.json)
(synced to clients). Enchanting is a separate axis from [Forge enhancement](enhancement.md): small utility and
conditional lines, never another big flat multiplier.

## 1. Lines, Caps and Budgets

- **Line caps**: `enchantments.json:limits.maxLinesDefault` lines, more (`enchantments.json:limits.maxLinesHighTier`) from item tier `enchantments.json:limits.highTierMinItemTier`.
- **Category budgets per item** (percent points): `enchantments.json:limits.offenseBudgetPercent`, `enchantments.json:limits.defenseBudgetPercent`, `enchantments.json:limits.utilityBudgetPercent`. A line costs
  `value(rank) x budgetScale`. An enchant can only roll while its rank I fits the remaining budget, and a rolled rank is
  lowered until it fits, so no item ever exceeds a budget (`Enchant_NeverExceedsCategoryBudgets`).
- **No duplicates, no conflicts**: an enchant appears once per item; `incompatibleWith` pairs (banes, leech, wood/ore, the two boot speed lines)
  never share an item.
- **No player level lock ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md))**: enchanted items apply their full lines regardless of character stage (`hale_heart` and `arcane_lining` scale with the item's own tier reference stage).
- **Balance bound** (`Enchant_FullyEnchantedTierN_WeakerThanTierNPlus2`): every budget-legal line set (any rank, any
  scroll) is enumerated for every weapon, with every conditional line counted as active. Every weapon stays below +25%
  of itself and below the weakest unenchanted tier N+2 weapon. This bounds the enchant axis only: the forge
  ([enhancement.md](enhancement.md)) is the main curve, and a +10 tier-N weapon stays below a +0 tier N+2 weapon.

## 2. Scrolls and Rank Odds

- **Enchanting scrolls** (`enchant_scroll_minor`, `enchant_scroll_greater`, `enchant_scroll_ancient`) add a line. A
  better scroll works on higher tiers and rolls higher ranks (`enchantments.json:ranks`).
- A **Cleansing Scroll** (`cleansing_scroll`) removes one chosen line and refunds nothing.
- A **Reroll Scroll** (`reroll_scroll`) re-rolls the rank of one chosen line (`enchantments.json:services.rerollWeights`).

Scrolls and **Arcane Dust** (`arcane_dust`) come from alchemy (`recipes.json`), drops (`loot.json`) and the wandering
trader (`traders.json`); the stronger scrolls are never sold. Treasure maps, the lucky wheel and the tower also give scrolls. The Gatherer's Luck tool line also finds dust.

## 3. Gold Cost — a Long-Term Grind

`gold = enchantments.json:cost.baseGoldByTier × (enchantments.json:cost.growthPercent / 100) ^ n`, where `n` is the number of
enchants ever applied to the item; the growth stops at `enchantments.json:cost.maxGrowthMultiplier`. The counter survives
a cleanse. A cleanse or a reroll pays the item's **current** grown cost (`enchantments.json:cost.serviceGoldPercent`), so
cleanse-and-retry loops get very expensive. Every action also spends its scroll.

`Enchant_CostCurve_MeetsGrindTargets` holds the targets against the real gold faucet (`HunterIncome.GoldPerHour`,
[ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)): the first enchant takes 1–2 h
of hunting, a full item 20–40 h, and chasing a perfect item 100 h or more. The measured hours are in
[the balance report](../balance/balance-report.md). Two deliberate choices:

- **Base gold follows income, not a fixed ratio.** Gold per hour rises slowly from tier to tier, so a base that grew by a
  fixed large factor would put the top tiers far out of reach. The first tier with an extra line keeps the base of the
  tier below it: the extra line already makes a full item cost about twice the hours.
- **Tier 1 may take 17 h for a full item.** Income there is so low that even the cheapest scroll takes a good part of an
  hour, and no base fits both the first enchant and the full item.

## 4. Enchant Pool

`enchantments.json:enchants` lists every line: its category, what it applies to, its effect, the value of each rank, its
budget cost, roll weight, lowest item tier and the lines it cannot share an item with. There are lines for weapons,
armour and accessories, tools, and anything that wears out. `hale_heart` and `arcane_lining` grant health or mana that
grows with the item's required level. Summed over every worn piece, ward lines shorten a status by a limited share, never
to immunity (`StatusDurationWard`), and Second Wind's stamina regeneration stops at
`EnchantProfile.MaxStaminaRegenBonus`.

An enchant only rolls where its effect can work (`EnchantmentCatalog.FitsItem`): the two durability effects need an item that wears out, so no accessory takes them.

Where each effect lands: weapon damage and harvest power in `ToolUsagePolicy`; crit, attack speed, move speed, armor,
health and mana in `CharacterStatCalculator`; durability loss in `DurabilityWear`; bane, executioner, lifesteal, mana on
hit and the bleed proc on basic weapon hits (melee swings and weapon shots, not skills) in `EnchantStrikeHooks`; reflect
on physical hits taken (never finishes a monster; shares under a point add up until whole points are reflected), and
lifesteal counts only the health a hit took; ward durations in `MonsterHitStatuses.OnMonsterHit`; stamina regen
and swing cost in `StaminaService`; projectile speed in `WeaponShot`; extra drop and Arcane Dust find in `PropYield`; Renewal Weave once a
minute on worn and held gear.

## 5. Server & Desktop Flow

1. Client sends `EnchantItem` (`0x50A8`: slot, expected item, scroll), `CleanseEnchant` (`0x50AA`) or `RerollEnchant` (`0x50AC`, both with the line), queued via ADR-017.
2. The server checks forge reach; `Enchanter.TryApply` checks item kind, scroll grade vs tier, line cap, pool, scroll and gold before
   spending; then takes the gold (`CurrencyReason.Enchanting`) and the scroll and rolls on `GameplayDomain.Enchant`
   (ADR-026).
3. The server sends the changed slots (`InventorySlotChangedEvent` with `EnchantLines` / `EnchantCount`), the stats and the
   wallet, then `EnchantItemReply` (`0x58A1`); others see the held weapon's enchant aura through `EntityEquipmentChangedEvent` (line count and dominant category packed in `WeaponEnchantLines`, see [Forge Enhancement §4](enhancement.md#4-visuals-forge-sheen-vs-enchant-aura)).
4. The client (the forge window's Enchant tab) plays the rune effect and lights the changed line; a refusal
   shakes the button and throws red sparks around the item. The piece stands on a stage, the carried scrolls
   are cells and each line shows its name and its effect. The reason a scroll cannot be used stands beside the button
   and no HUD sentence is raised. Item tooltips list each line with its rank and effect.
