# Character Progression: Attributes, Derived Stats & XP Curve

Data-driven character growth, combat mitigation, and experience curve ([ADR-021](adr/ADR-021-data-driven-character-progression.md)). All tuning lives in [`resources/config/progression.json`](../resources/config/progression.json) (synced per ADR-014); code lives in `engine/Carbon.Items/Progression`.

## 1. Attributes

| Attribute | Role | Per Point |
| :--- | :--- | :--- |
| **Vitality** (VIT) | Tank | +14 max HP, +0.7 defense, +0.15 HP/s regen |
| **Wisdom** (WIS) | Caster | +10 max MP, +1.2% spell power, +0.6 magic resist, +0.3 MP/s |
| **Power** (POW) | Physical | +1.2% attack, +2 stamina |
| **Agility** (AGI) | Tempo & dodge | +0.25% attack speed, +0.2% move speed, +1 evasion rating, +6 stamina |
| **Dexterity** (DEX) | Precision | +0.2% crit chance, +0.35% crit damage, +0.3% attack |

## 2. Derived Stats

`stat = base + perLevel × (level − 1) + Σ(points × perPoint) + gear` (clamped by caps):

| Stat | Base (Lv1) | Per Level | Cap | Notes |
| :--- | ---: | ---: | :--- | :--- |
| Max HP / MP / Stamina | 100 / 80 / 100 | +18 / +8 / +5 | — | — |
| Defense / Magic Resist | 2 / 1 | +1 / +0.6 | 75% reduction | Armor adds 50% of its defense to magic resist |
| Attack / Spell Power | ×1.00 / ×1.00 | +3% / +3% | — | Staves (`MagicFocus`) use spell power |
| Crit Chance / Damage | 0% (+weapon) / ×1.50 | — | 50% / ×2.50 | §4.1 |
| Attack / Move Speed | ×1.00 / ×1.00 | — | ×1.50 / ×1.25 | Attack speed divides 0.5s base cooldown |
| Evasion Rating | 0 | — | 30% dodge | §4.4 |
| HP / MP Regen | 3/s / 6/s | +0.25/s / +0.1/s | — | HP regen +1% max HP/s out of combat (6s) |

## 3. Attribute Points per Level

- **L2–20**: 4/level · **L21–50**: 5/level · **L51–80**: 6/level · **L81–99**: 7/level · **Milestones**: +5 bonus every 10th level (10..90). Total: 584 points at L99.

## 4. Combat Math

All damage resolves through `CombatDamage.TryResolve` (`ArmorDamageMitigation` for creatures, `ProgressionDamageMitigation` for players) using deterministic `CombatRoll.Roll(chance, nonce, salt)`:

### 4.1 Critical Hits
`critChance = min(50%, weaponCrit + DEX)`, `critMult = min(×2.5, 1.5 + DEX)`. Melee crits require an optimal swing.

### 4.2 Defense & Magic Resist
`reduction = min(75%, rating / (rating + 50 + 5 × attackerLevel))`; `damage = max(1, raw × (1 − reduction))`.

### 4.3 Physical vs Magical Damage
Monsters with any `Spell` attack (`ash_wraith`, `orc_shaman`) deal magical damage on `Spell` and `Projectile` hits (mitigated by magic resist); all other hits are physical.

### 4.4 Evasion
`dodge = min(30%, evasion / (evasion + 100 + 2 × attackerLevel))`. Dodged hits deal 0 damage ("Miss").

## 5. Experience Curve & Time-to-Level Targets

```
base = clamp(0.45 × monsterMaxHp + 4 × monsterLevel, 25, 4000) × 2 (elite) × 1.35 (night)
xp   = base × levelDifference(monsterLevel − playerLevel)
```
`levelDifference`: `1.0` within 5 levels below player, `−10%` per level beyond (floor `10%`), `+5%` per level above (cap `+25%`).

`experience.xpToNext` anchors (geometrically interpolated): L1 `14,500`, L10 `114k`, L20 `357k`, L30 `659k`, L50 `2.04M`, L70 `3.31M`, L90 `5.16M`, L98 `5.26M` (prompt #22: each gear band lasts long enough for its kit, `docs/balance`).

`TimeToLevelSimulationTests` kills only normal-rank monsters and enforces ~1,150h for L1→99 in that model: L1→10 (~33h), L10→20 (~42h), L20→30 (~75h), L30→50 (~232h), L50→80 (~448h), L80→99 (~317h), with all builds within 0.6–1.7× of balanced. With the rank XP of ADR-048 (elite or higher ranks pay `eliteMultiplier` and the rank's ×2.2–5), the whole-game simulation (`tools/balance-sim`, `docs/balance`) measures ~330h, with every gear tier's kit complete inside its band.

## 6. Respec & Wiring

- **Respec**: Retired from UI/wire ([ADR-034](adr/ADR-034-retire-gold-attribute-reset.md)) pending respec-scroll item; `CharacterProgressionService.TryResetAttributes` retains the `50 + 20 × level` gold logic (free ≤ L10). Over-budget saves refund on load.
- **Wiring**: `progression.json` hot-reloads on server (`CharacterProgressionService`, ADR-017 tick queue) and syncs to desktop `CharacterSheetModalWidget` (`[Y]`) + `CharacterStatsPreview` (`CharacterStatCalculator`).

## 7. Equipment level requirements

Every equippable item (any `equipSlot` other than `None`: weapons, armour, tools, accessories) has a `requiredLevel` (`1..99`, default `1`) in `items.json`. The data follows one tier→level table; the loader fails fast outside `1..99`.

| Tier | 1 | 2 | 3 | 4 | 5 | 6 |
| :--- | :-: | :-: | :-: | :-: | :-: | :-: |
| `requiredLevel` | 1 | 8 | 20 | 35 | 55 | 75 |

One-offs: `iron_sword` and `arcane_staff` are tier 2 but stay level 1 because the starter loadout grants them.

- **Equip**: moving or quick-equipping into an equipment slot (`36..41`) is rejected (`OpStatus.Invalid`) when `player.Level < requiredLevel`. `PlayerInventoryLayout.TryMoveOrEquipSlot` takes the level, so the engine rule stays pure; the client runs the same check before sending, so it never flickers.
- **Already equipped**: gear above the player's level is not unequipped, but `CharacterStatCalculator.SumGear` gives it **no stats** (armour, accessories and the held weapon) until the level is met.
- **Hotbar tools/weapons** are held, not equipped, so the held slot is the hand-slot equip point: an under-levelled weapon or tool is treated as bare hands (`ToolUsagePolicy.GetWieldable`). It deals no weapon damage, gives no harvest tier and no stat bonuses until the level is met. Equipped armour keeps wearing down while under-levelled (wear is intentionally unchanged).
- **Client**: tooltip line "Requires Level N" (red when unmet) and a red slot tint.
