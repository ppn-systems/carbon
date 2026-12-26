# Forge Enhancement (+0..+10)

Server-authoritative gear enhancement at a Forge Anvil or Master Blacksmith ([ADR-024](adr/ADR-024-forge-enhancement-outcomes.md)). Forging is a long, bounded grind: +10 adds **+35% stats** in total and **+50% max durability**, and never lifts an item past the tier ladder. All numbers live in [`resources/config/enhancement.json`](../resources/config/enhancement.json) (synced per ADR-014) and are read by `ItemEnhancementPolicy` / `EnhancementTable`.

## 1. Bonus by Level

`statBonusPercentByLevel` scales weapon damage, harvest power, armor and the other forged stats; `durabilityBonusPercentByLevel` scales max durability. Both are diminishing or flat, never steep.

| Level | +0 | +1 | +2 | +3 | +4 | +5 | +6 | +7 | +8 | +9 | +10 |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Stats | 0% | +4% | +8% | +12% | +15% | +18% | +21% | +24% | +27% | +31% | **+35%** |
| Max durability | 0% | +5% | +10% | +15% | +20% | +25% | +30% | +35% | +40% | +45% | **+50%** |

**Ladder rule** (`ForgeBalanceTests`): for every weapon and armour slot, a +10 tier-N item is weaker than the weakest +0 tier-N+2 item, and +10 plus its best budget-legal enchant set ([ADR-052](adr/ADR-052-enchanting.md): flat damage and every bane/executioner line counted as active, or the armor line) stays below +0 tier N+2 + 10%. Example: a +10 copper sword deals 26 × 1.35 = 35.1, below the 38 of the weakest tier-3 weapon (was 57 under the old flat +12% per level). The binding weapon pairs are the tier-3 Crystal Staff (44 × 1.35 × 1.24 enchant = 73.7 < 68 × 1.10 = 74.8, the weakest tier-5 weapon) and the tier-4 Ember Blade (58 × 1.35 × 1.24 = 97.1 < 89 × 1.10 = 97.9, the Roc Galeforce Bow, the weakest tier-6 weapon); for boots, +10 Iron Boots 6 × 1.35 = 8.1 < Wildhide Boots 9.

## 2. Outcomes, Costs & Protection Scrolls

The outcome odds are unchanged from ADR-024 and the same for every tier:

| Attempt | Success | No change | Drop −1 | Destroyed | Level gold |
| :--- | ---: | ---: | ---: | ---: | ---: |
| +0 → +4 | 100% → 70% | 0% → 30% | 0% | 0% | 1 → 6 |
| +5 → +7 | 60% → 40% | 25% → 30% | 15% → 30% | 0% | 8 → 15 |
| +8 → +10 | 30% → 20% | 30% | 30% → 35% | 10% → 15% | 20 → 26 |

**Cost of one attempt** = level gold × the item tier's `goldMultiplier`, plus one of the tier's ingot (smelting, [ADR-053](adr/ADR-053-smelting-furnace.md)) and, for the attempts toward +7..+10, one of the tier's rare catalyst drop:

| Item tier | Gold × | Gold per attempt (+0 → +10) | Ingot | Catalyst (+7..+10) |
| :--- | ---: | ---: | :--- | :--- |
| 1 | 8 | 8 → 208 | copper_ingot | wolf_fang |
| 2 | 24 | 24 → 624 | iron_ingot | stone_core |
| 3 | 160 | 160 → 4,160 | steel_ingot | rough_gem |
| 4 | 320 | 320 → 8,320 | silverthorn_ingot | matriarch_gland (boss) |
| 5 | 1,100 | 1,100 → 28,600 | emberite_ingot | rootwarden_heart (boss) |
| 6 | 2,200 | 2,200 → 57,200 | starfall_ingot | tempest_plume (boss) |

- **Protection scrolls**: `forge_ward_scroll` (205, vendor 90g) turns Drop −1 → No change; `blessed_forge_scroll` (206, alchemy 180g: a ward scroll + 3 mana crystals) turns Drop −1 or Destroyed → No change. Refused on levels where they have no effect.
- **Expected gold fees (+0→+10, tier 3)**: ~77.9 attempts / 148,650g / 1.91 destroyed unprotected; ~20.3 attempts / 46,317g / 14.5 blessed scrolls with a blessed scroll on every risky attempt (`ForgeEnhancerTests` Monte Carlo within 6%).

## 3. Hours to +10

Expected value of taking a fresh item from +0 to +10 (`ForgeCost_HoursToPlusTen_MeetsGrindTargets`): every attempt pays the fee, the ingot, the catalyst and the chosen scroll at base price; a destroyed item costs the dearest item of its tier and restarts at +0; each level uses whichever of no scroll / ward / blessed is cheapest in expectation. Income is `GameEconomy.EstimateBandKillGoldPerHour` ([ADR-081](adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md)) averaged across each tier's stage band (`1–7`, `8–19`, `20–34`, `35–54`, `55–74`, `75–100`), matching both unit tests and `Carbon.BalanceSim`:

| Item tier | Stage band | Expected cost | Band income (g/h) | Hours | Target | Scrolls used (+0 … +9) |
| :--- | :--- | ---: | ---: | ---: | :--- | :--- |
| 1 | 1–7 | 4,132 | 340 | 12.1 | 10–20 h | ward +7, blessed +8..+9 |
| 2 | 8–19 | 9,923 | 706 | 14.1 | 10–20 h | ward +6..+7, blessed +8..+9 |
| 3 | 20–34 | 50,871 | 1,085 | 46.9 | 40–80 h | ward +5..+7, blessed +8..+9 |
| 4 | 35–54 | 100,482 | 1,627 | 61.8 | 40–80 h | ward +5..+7, blessed +8..+9 |
| 5 | 55–74 | 326,992 | 2,197 | 148.8 | 120+ h | ward +5..+7, blessed +8..+9 |
| 6 | 75–100 | 646,808 | 2,915 | 221.9 | 120+ h | ward +5..+7, blessed +8..+9 |

## 4. Visuals: Forge Sheen vs Enchant Aura

Forge changes the item itself; Enchant surrounds it. Both are drawn by the same code on inventory, hotbar, tooltip, forge and enchant icons, ground loot and the held weapon (`GearIcon`, `ForgeSheen`, `EnchantAura`) and animate without allocating.

Only the metal changes: fills with a saturation under 0.35 take a three-value ramp on their authored luminance (shade under 0.6, middle under 0.87, light above), so blade, guard and grip stay apart. Wood, leather, gems and the dark outline keep their authored colours.

| Forge level | The item (shade, middle, light) | Around it |
| :--- | :--- | :--- |
| +1..+3 | authored metal with a whiter light value `#F8FCFF` | nothing |
| +4..+6 | steel blue `#2E4A78`, `#6FA0E8`, `#D6E8FF` | a faint rim |
| +7..+8 | violet `#3F2A6B`, `#9A6BE0`, `#EAD9FF` | a rim and a slow light sweep |
| +9 | amber `#6B3410`, `#E08A2C`, `#FFE0A8` | rim and sweep |
| +10 | gold `#6E4A0A`, `#F2BE3A`, `#FFF6C8` | a breathing rim, a quicker sweep, 3 sparkle pixels |

The slot shows the `+N` badge in the band colour and no frame of its own; its border stays the rarity.

The **rim** is one pixel in the band colour outside the dark outline (`ForgeRim`), from +4 whatever the item is made of, so a leather boot shows its forge too; an enchanted item carries its aura there instead. The **sweep** lights only the light value. At Low quality only the ramp shows. With reduced flashes the icons in the hotbar, the inventory and the forge window show the ramp only, with a still enchant outline; the held weapon in the world and ground loot show the ramp only too, so nothing breathes or sweeps (their enchant aura is unchanged).

The **enchant aura** is a one-pixel outline that hugs the item's silhouette, lit by a bright spot that orbits it, plus rune motes circling the item (2 / 3 / 4 / 6 for 1–4 lines; the outline also strengthens). Its colour is the dominant category: offense crimson, defense azure, utility emerald; a tie is mixed and shifts through all three. A successful enchant bursts in the aura colour. Other players see the same aura on a held weapon or a dropped item: the server packs the line count and the category into `WeaponEnchantLines` (`EnchantGlow`, no layout change, [ADR-054](adr/ADR-054-enchant-glow-replication-byte.md)). Worn armour shows both effects on your own character; other players' armour does not (the packets carry no per-armour data).

![Forge and enchant icons](screenshots/forge_enchant_icons.png)
![Held weapons](screenshots/forge_enchant_held.png)
![Held +8 sword in the world](screenshots/forge_held_world.png)

Review with `Carbon.ScreenshotTool --showcase <dir>` (`gear_effects_icons.bmp`, `gear_effects_held_*.bmp`) and the `gear_held_world` capture scenario.

## 5. Server & Desktop Flow

1. Client sends `0x4005` (`SlotIndex`, `ProtectionItemId`), queued via ADR-017.
2. `ForgeEnhancer.TryEnhance` validates forge reach, materials, scroll, and gold atomically, then rolls via `ForgeEnhancer.CreateRandom` using the ADR-026 secret key.
3. Writes slot + wallet (`CurrencyReason.Enhancement`), sends `EnhancementResult` (`0x4031`), and broadcasts `EnhancementAnnouncement` (`0x4032`) on +7+ success or destruction.
4. Client (`ForgeAnvilModalWidget`, `[U]`, + `ForgeEnhancementVfx`) plays charge-up and outcome VFX from `LastForgeOutcome` only.

## 6. Enchanting

The forge window's **Enchant** tab adds random utility lines with scrolls and gold, a separate axis from +N: see
[Enchanting](enchanting.md) ([ADR-052](adr/ADR-052-enchanting.md)).
