# Character Progression: Attributes, Derived Stats & XP Curve

Data-driven character growth, combat mitigation, and experience curve ([ADR-021](adr/ADR-021-data-driven-character-progression.md)). All tuning lives in [`resources/config/progression.json`](../resources/config/progression.json) (synced per ADR-014); code lives in `engine/Carbon.Items/Progression`.

## 1. Attributes

| Attribute | Role | Per Point |
| :--- | :--- | :--- |
| **Vitality** (VIT) | Tank | +28 max HP, +1.5 defense, +0.35 HP/s regen |
| **Wisdom** (WIS) | Caster | +18 max MP, +2.8% spell power, +1.2 magic resist, +0.55 MP/s |
| **Power** (POW) | Physical | +2.8% attack, +4 stamina |
| **Agility** (AGI) | Tempo & dodge | +0.25% attack speed, +0.2% move speed, +1.2 evasion rating, +8 stamina |
| **Dexterity** (DEX) | Precision | +0.2% crit chance, +0.35% crit damage, +0.6% attack |

## 2. Derived Stats

`stat = base + Σ(points × perPoint) + gear` (clamped by caps; leveling up grants attribute points and skill points with no automatic stat growth):

| Stat | Base (Lv1) | Cap | Notes |
| :--- | ---: | :--- | :--- |
| Max HP / MP / Stamina | 100 / 80 / 100 | — | Raised only by attribute points and gear |
| Defense / Magic Resist | 2 / 1 | 75% reduction | Armor adds 50% of its defense to magic resist |
| Attack / Spell Power | ×1.00 / ×1.00 | — | Staves (`MagicFocus`) use spell power |
| Crit Chance / Damage | 0% (+weapon) / ×1.50 | 50% / ×2.50 | §4.1 |
| Attack / Move Speed | ×1.00 / ×1.00 | ×1.50 / ×1.40 | Attack speed divides 0.5s base cooldown |
| Evasion Rating | 0 | 30% dodge | §4.4 |
| HP / MP Regen | 3/s / 6/s | — | HP regen +0.5% max HP/s out of combat (6s) |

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
base = clamp(0.45 × monsterMaxHp + 4 × monsterLevel, 25, 4000) × 1.35 (night)
xp   = base × rankExperienceMultiplier × levelDifference(monsterLevel − playerLevel)
```
`rankExperienceMultiplier` comes from the rank tier in `spawning.json` (Normal `1`, Veteran `1.45`, Elite `2.2`, Champion `3.4`, Mythic `5`, Boss `2`). It is the whole rank bonus: monster kills no longer also apply `experience.kill.eliteMultiplier` (#283).
`levelDifference`: `1.0` within 5 levels below player, `−10%` per level beyond (floor `10%`), `+5%` per level above (cap `+25%`).

`experience.xpToNext` anchors (geometrically interpolated): L1 `450`, L10 `5,000`, L20 `16,000`, L30 `44,000`, L50 `135k`, L70 `315k`, L90 `700k`, L98 `870k`.

`TimeToLevelSimulationTests` enforces ~150h total (120–180h band, ~150h simulated) for L1→99: L1→10 (~1.2h), L10→20 (~3.2h), L20→30 (~5.8h), L30→50 (~20h), L50→80 (~59h), L80→99 (~61h). Round 4 raised these from ~100h because the owner accepted slower levelling for higher difficulty, with all builds within 0.6–1.7× of balanced.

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
