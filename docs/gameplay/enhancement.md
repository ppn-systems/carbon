# Forge Enhancement (+0..+10)

Server-authoritative gear enhancement at a Forge Anvil or Master Blacksmith ([ADR-024](../adr/ADR-024-forge-enhancement-outcomes.md)). Forging is a long, bounded grind: a forged item gains stats and durability and never climbs past the tier ladder. All numbers live in [`resources/config/enhancement.json`](../../resources/config/enhancement.json) (synced per ADR-014) and are read by `ItemEnhancementPolicy` / `EnhancementTable`.

## 1. Bonus by Level

`enhancement.json:statBonusPercentByLevel` scales weapon damage, harvest power, armor and the other forged stats; `enhancement.json:durabilityBonusPercentByLevel` scales max durability. Both grow slowly, never steeply.

**Ladder rule** (`ForgeBalanceTests`): for every weapon and armour slot, a +10 tier-N item is weaker than the weakest +0 tier-N+2 item, and +10 plus its best budget-legal enchant set ([ADR-052](../adr/ADR-052-enchanting.md): flat damage and every bane/executioner line counted as active, or the armor line) stays below +0 tier N+2 + 10%.

## 2. Outcomes, Costs & Protection Scrolls

The odds of each level are in `enhancement.json:levels` and are the same for every tier. Low levels cannot lose anything. From `enhancement.json:downgradeMinLevel` a failed attempt can drop a level, and from `enhancement.json:destroyMinLevel` it can destroy the item.

**Cost of one attempt**: the level's gold times the item tier's `goldMultiplier`, plus the tier's ingot (smelting, [ADR-053](../adr/ADR-053-smelting-furnace.md)). The last levels also take the tier's rare catalyst drop. Ingot and catalyst of each tier are in `enhancement.json:tiers`; the higher tiers ask for a boss drop.

- **Protection scrolls**: `forge_ward_scroll` turns Drop −1 into No change; `blessed_forge_scroll` turns Drop −1 or Destroyed into No change. A scroll is refused on a level where it has no effect.

## 3. Time to +10

A full +10 is a long grind that grows with the tier. `ForgeCost_HoursToPlusTen_MeetsGrindTargets` holds the hours of each tier inside its target and prints the expected cost, counting fees, materials, the cheapest scroll at each level and the replacement of a destroyed item. The measured values are in [the balance report](../balance/balance-report.md).

## 4. Visuals: Forge Sheen vs Enchant Aura

Forge changes the item itself; Enchant surrounds it. Both are drawn by the same code on inventory, hotbar, tooltip, forge and enchant icons, ground loot and the held weapon (`GearIcon`, `ForgeSheen`, `EnchantAura`) and animate without allocating.

Only the metal changes: fills with a saturation under `ItemArtTint.MetalSaturation` take a three-value ramp on their authored luminance (shade under `ItemArtTint.ShadeBelow`, light from `ItemArtTint.LightFrom`, middle between), so blade, guard and grip stay apart. Wood, leather, gems and the dark outline keep their authored colours.

The colours of each band are in `EnhancementTierStyles`.

| Forge level | The item | Around it |
| :--- | :--- | :--- |
| +1..+3 | authored metal with a whiter light value | nothing |
| +4..+6 | steel blue | a faint rim |
| +7..+8 | violet | a rim and a slow light sweep |
| +9 | amber | rim and sweep |
| +10 | gold | a breathing rim, a quicker sweep, 3 sparkle pixels |

The slot shows the `+N` badge in the band colour and no frame of its own; its border stays the rarity.

The **rim** is one pixel in the band colour outside the dark outline (`ForgeRim`), from +4 whatever the item is made of, so a leather boot shows its forge too; an enchanted item carries its aura there instead. The **sweep** lights only the light value. At Low quality only the ramp shows. With reduced flashes the icons in the hotbar, the inventory and the forge window show the ramp only, with a still enchant outline; the held weapon in the world and ground loot show the ramp only too, so nothing breathes or sweeps (their enchant aura is unchanged).

The **enchant aura** is a one-pixel outline that hugs the item's silhouette, lit by a bright spot that orbits it, plus rune motes circling the item (more motes and a stronger outline with more lines). Its colour is the dominant category: offense crimson, defense azure, utility emerald; a tie is mixed and shifts through all three. A successful enchant bursts in the aura colour. Other players see the same aura on a held weapon or a dropped item: the server packs the line count and the category into `WeaponEnchantLines` (`EnchantGlow`, no layout change, [ADR-054](../adr/ADR-054-enchant-glow-replication-byte.md)). Worn armour shows both effects on your own character; other players' armour does not (the packets carry no per-armour data).

![Blacksmith Forge](../screenshots/readme/forge-en.png)

Review with `Carbon.ScreenshotTool --showcase <dir>` (`gear_effects_icons.bmp`, `gear_effects_held_*.bmp`) and the `gear_held_world` capture scenario.

## 5. Strike Until It Rises

One press asks for up to 1, 10 or 100 attempts ([ADR-197](../adr/ADR-197-strike-until-it-rises.md)). The server makes them one after another, each with its own roll and full price, and stops at the first of:

- an attempt raised the item a level, also one that only won a dropped level back (a drop alone does not stop the series);
- the item broke;
- gold, a material or the picked protection scroll is short for the next attempt;
- the count is used up.

A series is exactly as good as the same number of single presses. A picked scroll is spent on each attempt it can change something on, and the series never goes on unprotected because the scrolls ran out. If even the first attempt cannot be paid, nothing is spent.

The window keeps the count chosen while it is open and returns to `x1` for another piece. Under the button stands how many attempts the bag and purse pay for at this level. Where a series could break the item (a row that can destroy and no scroll that prevents it), `x10` and `x100` take a second press. After the reply the hammer plays one short volley whatever the count, then the net outcome, and a line says how the series ended and what it cost. Deeds, quests and experience count the level won; the world is told once, about how the series ended.

## 6. Server & Desktop Flow

1. Client sends `UpgradeInventoryItem` (`0x50A0`: `SlotIndex`, `ProtectionItemId`, `Attempts`), queued via ADR-017. A count outside 1 to 100 is refused by the packet's bounds.
2. The server checks forge reach; `ForgeSeries` runs the attempts through `ForgeEnhancer`, which validates materials, scroll and gold before each one, and rolls with `ForgeEnhancer.CreateRandom` using the ADR-026 secret key.
3. It writes the slot and wallet (`CurrencyReason.Enhancement`), sends `UpgradeInventoryItemReply` (`0x50A1`) with what the series did and cost, and broadcasts `EnhancementAnnouncedEvent` (`0x58A0`) at most once, on the outcomes that `enhancement.json:announce` names.
4. The client (`ForgeAnvilModalWidget`, `GameAction.Forge`, + `ForgeEnhancementVfx`) plays charge-up and outcome VFX from the reply only.

## 7. Enchanting

The forge window's **Enchant** tab adds random utility lines with scrolls and gold, a separate axis from +N: see
[Enchanting](enchanting.md) ([ADR-052](../adr/ADR-052-enchanting.md)).
