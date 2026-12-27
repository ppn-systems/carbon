# Character Progression: Power (SM), Potential (TN), Realms & Timed Skill Mastery

Data-driven, uncapped character growth, direct attribute allocation, Dark Fantasy Power Realms, 7-rank timed skill mastery, and combat mitigation ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md), superseding [ADR-021](../adr/ADR-021-data-driven-character-progression.md) and [ADR-056](../adr/ADR-056-leveling-vs-gear-grind-targets.md)). All tuning lives in [`resources/config/progression.json`](../../resources/config/progression.json) (synced per ADR-014); engine rules live in `engine/Carbon.Progression`, and server orchestration lives in `server/Carbon.Application/World/Progression`.

---

## 1. Uncapped Power (`SM`) & Potential (`TN`)

Players do not have a fixed `1..99` character level or equip/craft `requiredLevel` locks:

- **Power (`SM`)**: Cumulative 64-bit (`ulong`, starting at `100`) combat mastery score. Determines the character's **Dark Fantasy Power Realm** (`1..12`), unlocks higher attribute step caps and skill ranks, and maps to an equivalent monster stage (`PowerStageCurve.GetEquivalentStage(power)`, `1..65,535`) for anti-farm gray-mob checks, loot keep penalties, and death gold floors.
- **Potential (`TN`)**: Spendable 64-bit (`ulong`, starting at `0`) growth currency earned alongside `SM` on every damaging hit and killing blow, and awarded by daily bounty contracts (`BountyService`). Spent on **9 direct attributes** (`EntityAllocatePoint`) and **7-rank timed skill training** (`SkillTrainingRequest`).
- **Open-Ended Equipment & Crafting**: Equippable gear and crafting stations impose **no player level gate** (`effectiveLevel = ushort.MaxValue`); progression is driven by biome exploration, material gathering, forging (`+0..+10`), and enchanting.

### Per-Hit & Kill Reward Formula

Each spawned monster holds a finite `KillRewardPool` sized from its scaled max health, monster level, rank multiplier (`spawning.json`), and day/night state:

```
basePool   = max(25, 0.45 × monsterMaxHp + 4 × monsterLevel) × 1.35 (night)
rankedPool = basePool × rankExperienceMultiplier
reward     = rankedPool × stageDifference(monsterLevel − playerEquivalentStage) × farStages(min(monsterLevel, playerEquivalentStage))
```

- Damaging hits drain a proportional slice of `rankedPool` (`ComputeHitReward`), and the killing blow drains the remaining pool, granting identical `SM` and `TN` without over-farming regenerating targets.
- `rankExperienceMultiplier`: Normal `1.0`, Veteran `1.45`, Elite `2.2`, Champion `3.4`, Mythic `5.0`, Boss `2.0`.
- `stageDifference`: `1.0` within `5` stages below the player, `−12%` per stage beyond (floor `0%` on non-lethal pokes, `+1` minimum on kill), `+5%` per stage above (cap `+25%`).
- `farStages`: `1.0` up to stage `155`, then `+3%` compounded for each stage (`experience.kill.farStages`, [ADR-186](../adr/ADR-186-the-long-way-up.md)). How many hours the Power Realms take is in the [balance report](../balance/balance-report.md).

---

## 2. Dark Fantasy Power Realms (12 Tiers)

Crossing a realm threshold (`PowerRealmConfig.CrossedRealm`) triggers breakthrough banners, audio cues, overhead `[Realm Title] Name` nameplates (toggleable via `DisplaySettings.ShowRealmTitles`), and raises per-attribute step caps:

| Tier | Realm Code | Min Power (`SM`) | Equiv. Stage | Core Step Cap | Special Step Cap |
| ---: | :--- | ---: | ---: | ---: | ---: |
| 1 | `forsaken_stray` | 0 | 1 | 25 | 2 |
| 2 | `ash_initiate` | 10,000 | 6 | 50 | 4 |
| 3 | `ironblood_wanderer` | 50,000 | 14 | 80 | 6 |
| 4 | `blackbrand_warden` | 250,000 | 25 | 120 | 8 |
| 5 | `bloodsworn_knight` | 1,500,000 | 45 | 180 | 10 |
| 6 | `abysswalker` | 10,000,000 | 79 | 260 | 12 |
| 7 | `runebound_inquisitor` | 50,000,000 | 116 | 360 | 14 |
| 8 | `dreadlord_of_dusk` | 250,000,000 | 153 | 500 | 16 |
| 9 | `voidcrown_sovereign` | 1,500,000,000 | 194 | 700 | 18 |
| 10 | `eclipsed_demigod` | 10,000,000,000 | 238 | 1,000 | 19 |
| 11 | `harbinger_of_ruin` | 50,000,000,000 | 275 | 1,500 | 20 |
| 12 | `abyssal_elder_god` | 200,000,000,000 | 306 | Unlimited (`∞`) | 20 |

---

## 3. Nine Direct Attributes & `TN` Cost Curves

Every attribute maps 1-to-1 to combat or mobility stats (`PrimaryAttributeId` `0..8`). Step `n` (`0`-indexed) costs `baseCost + linearCost × n + quadraticCost × n²` `TN` (evaluated with overflow-safe `UInt128` arithmetic for `+1` / `+10` / `+100` batch allocations). `attributeCosts` must list all nine curves and `powerRealms.tiers` at least one realm; no default in code replaces a missing one:

| ID | Attribute | Category | Gain per Step | `TN` Cost Curve (`base / linear / quad`) | Hard Cap |
| ---: | :--- | :--- | :--- | :--- | :--- |
| 0 | **MaxHealth** | Core | `+24` Max HP | `100 / 35 / 2` | Realm Core Cap (`∞` at T12) |
| 1 | **MaxMana** | Core | `+20` Max MP | `100 / 35 / 2` | Realm Core Cap (`∞` at T12) |
| 2 | **Attack** | Core | `+3%` Physical Attack | `600 / 220 / 16` | Realm Core Cap (`∞` at T12) |
| 3 | **SpellPower** | Core | `+3%` Spell Power | `600 / 220 / 16` | Realm Core Cap (`∞` at T12) |
| 4 | **Defense** | Core | `+2.0` Defense | `250 / 90 / 6` | Realm Core Cap (`∞` at T12) |
| 5 | **MagicResist** | Core | `+2.0` Magic Resist | `250 / 90 / 6` | Realm Core Cap (`∞` at T12) |
| 6 | **MaxStamina** | Special | `+10` Max Stamina | `1,500 / 2,500 / 800` | `20` steps (`+200` Stamina) |
| 7 | **Critical** | Special | `+1%` Crit Chance, `+3%` Crit Damage | `8,000 / 15,000 / 5,000` | `20` steps (`+20%` Crit, `+60%` Crit Dmg) |
| 8 | **Agility** | Special | `+1%` Atk Speed, `+0.75%` Move Speed, `+2.0` Evasion | `5,000 / 10,000 / 3,500` | `20` steps |

### Attribute Respec (`marrow_cleansing_elixir`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md))

Consuming **Marrow-Cleansing Elixir** (*Tẩy Tủy Đan*, item `370`, crafted at an Alchemy Bench via `refine_marrow_cleansing_elixir`, looted from subterranean Boss Crypts and World Bosses, or purchased at `scroll_merchant` for `25` Diamonds) — either from the hotbar or via the **Respec** confirmation dialog inside Character Info (`[C]` / Details, `CharacterRespecRequest` `0x120A`) — resets all 9 direct attributes (`0..8`) to `0` and refunds **100% of spent `Potential (TN)`** (`AttributeSteps.ComputeTotalSpentPotential`). `Power (SM)`, the Power Realm, learned `SkillRanks`, the equipped skill slots, and active `TrainingSkillId` are preserved; `Health`, `Mana`, and `Stamina` clamp cleanly to the updated maxima, and attempts with `0` allocated steps are refused without consuming an item.

---

The character sheet shows each attribute's points of the realm's cap, what a point gives, and the price; its tips quote the mitigation curves and caps of this file, so no number of them stands in client code or in a language file ([the sheet](../art/hud-ui.md#the-character-sheet)). Players read `TN` as Potential and `SM` as Power wherever there is room.

## 4. Base Stats, Derived Stats & Combat Math

`stat = base + raceModifiers + Σ(steps × perStep) + gear` (clamped by `caps` in `progression.json`):

| Stat | Base | Cap | Notes |
| :--- | ---: | :--- | :--- |
| Max HP / MP / Stamina | 100 / 80 / 100 | — | Raised by direct attribute steps, race modifiers, and gear |
| Defense / Magic Resist | 2 / 1 | 75% reduction | Equipped armor adds 50% of its Defense to Magic Resist |
| Attack / Spell Power | ×1.00 / ×1.00 | — | Staves (`MagicFocus`) scale with Spell Power |
| Crit Chance / Crit Damage | 0% (+weapon) / ×1.50 | 50% / ×2.50 | Melee crits require an optimal swing |
| Attack / Move Speed | ×1.00 / ×1.00 | ×1.50 / ×1.40 | Attack speed divides the `0.5s` base swing interval |
| Evasion Rating | 0 | 30% dodge | `dodge = min(30%, evasion / (evasion + 100 + 2 × attackerLevel))` |
| HP / MP Regen | 3/s / 6/s | — | Out-of-combat HP regen adds `+1.75%` Max HP/s |

- **Critical chance** is one roll. A melee swing adds blade or unarmed mastery to the derived chance and the `50%` cap holds for the sum; the bonus of a skill tier (`+10%` at tier 2, `+20%` at tier 3) comes on top of the cap.
- **Attack speed** counts below a whole tick: the part of a tick a swing cooldown cannot hold goes to the next swing, so the average interval is exactly `0.5s / speed`. An attack that arrives within `0.45s` of the end of the cooldown waits for it, so a held button swings at that interval.
- **Physical & Magical Mitigation**: `reduction = min(75%, rating / (rating + 50 + 5 × attackerLevel))`; `damage = max(1, raw × (1 − reduction))`. Monsters with `Spell` attacks deal magical damage on `Spell` and `Projectile` hits.

### Armor set bonuses ([ADR-087](../adr/ADR-087-armour-set-bonuses.md), [ADR-098](../adr/ADR-098-armour-set-values.md))

The head, chest, legs and feet pieces of one theme form a set. Members and bonuses are data (`resources/config/item_sets.json`, synced to clients). Wearing two pieces gives the first bonus; all four give both.

| Set (tier) | 2 pieces | 4 pieces |
| :--- | :--- | :--- |
| Leather (1) | +5% stamina regen | +3% move speed |
| Iron (2) | +4% armor | +3.5% max HP |
| Crystal (3) | +6% max MP | +2% crit chance |
| Wildhide (4) | +1.5% crit chance | +5% move speed |
| Chitin (5) | +3% armor | 4% thorns |
| Stormscale (6) | +2% damage | +2.5% attack speed |

A set percent adds to the enchant percent of the same kind before it applies, and the usual caps still hold. Armor percent raises the defense of the worn armor and accessories; max HP and MP percent raise the total. Enhancement does not raise a bonus. A piece counts while it is worn, so a broken piece stops counting. The tooltip names the set, counts the worn pieces, highlights the reached bonuses and lists what equipping the item would gain or lose. No bonus raises a tier's kill speed or survivability by more than 5% in the balance simulation ([ADR-098](../adr/ADR-098-armour-set-values.md) lowered the Iron and Stormscale values).

---

## 5. Seven-Rank Timed Skill Mastery & Diamond Tome Shop

All 15 skills (9 active + 6 passive) advance from **Rank 1 to Rank 7 (`Cấp 1..7`)**. Direct skill point allocation inside `[E]` is disabled (`OpStatus.Forbidden`); skills are learned and upgraded through two server-authoritative paths. A character who is rooted or stunned cannot use a dash skill, and the refused press spends nothing; other skills work while rooted.

1. **Timed NPC Training (`SkillTrainingService`)**: At any `SkillMaster` NPC (`scroll_merchant`, ID `209` in Skyhaven and Overworld villages), a character may train one skill rank at a time by meeting `RequiredPower` and spending `PotentialCost` (scaled by the skill's `tierMultipliers`: `1.0×`, `2.5×`, or `5.0×`). Wall-clock `TrainingFinishUtcMs` continues advancing offline and can be completed early with Diamonds (`SkillTrainingOp.SkipWithDiamonds`).
2. **Instant Multi-Scroll Mastery (`Diamond Tome Shop`)**: `scroll_merchant` operates a Diamond-only (`CurrencyKind.Diamond`) Tome Shop stocking all 15 skill scrolls (`maxStack: 999`). Consuming `1 / 3 / 7 / 15 / 30 / 60 / 100` matching scrolls while meeting `RequiredPower` upgrades the skill by `+1` rank immediately.

A finished training is announced once, also at the next login: the server only clears it, so the client keeps the training it last saw running in `heroes.ini` (`training.<character id>`) and tells its end by the skill's rank. A cancelled one says nothing.

| Target Rank | Base Required `SM` | Base `TN` Cost | Base Duration | Max Skip Diamonds | Scroll Count |
| ---: | ---: | ---: | ---: | ---: | ---: |
| Cấp 1 | 2,000 | 10,000 | 30m (`1,800s`) | 2 | 1 |
| Cấp 2 | 50,000 | 100,000 | 3h (`10,800s`) | 6 | 3 |
| Cấp 3 | 500,000 | 800,000 | 12h (`43,200s`) | 18 | 7 |
| Cấp 4 | 5,000,000 | 5,000,000 | 36h (`129,600s`) | 45 | 15 |
| Cấp 5 | 30,000,000 | 30,000,000 | 3d (`259,200s`) | 90 | 30 |
| Cấp 6 | 150,000,000 | 150,000,000 | 5d (`432,000s`) | 160 | 60 |
| Cấp 7 | 800,000,000 | 600,000,000 | 7d (`604,800s`) | 250 | 100 |

**Passive mastery damage** is `1 + rank × damageBonusRatioPerRank` of its entry in [`skills.json`](../../resources/config/skills.json). The masteries' crit, mana, projectile speed and harvest bonuses are fixed in `SkillMasteryPolicy`.

**Cooldowns outlive leaving.** A relog, portal, waystone or recall keeps the running skill and potion cooldowns, less the time away. The server holds them in memory only and forgets a character once all of theirs are over, so a restart clears them.

---

## 6. Unlimited Monster Scaling

`resources/config/spawning.json` scales monster levels up to `65,535` (`ushort.MaxValue`) as players venture deeper from `(0, 0)`, with `hp`, `damage`, and `armor` multipliers uncapped up to `1,000,000,000×` (`speed` capped at `1.3×`). Any monster or loot entry configured with `maxLevel >= 100` is treated as open-ended (`100..65,535`).
