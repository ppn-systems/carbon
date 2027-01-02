# Character Progression: Power (SM), Potential (TN), Realms & Timed Skill Mastery

Data-driven, uncapped character growth, direct attribute allocation, Dark Fantasy Power Realms, timed skill mastery, and combat mitigation ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md), superseding [ADR-021](../adr/ADR-021-data-driven-character-progression.md) and [ADR-056](../adr/ADR-056-leveling-vs-gear-grind-targets.md)). All tuning lives in [`resources/config/progression.json`](../../resources/config/progression.json) (synced per ADR-014); engine rules live in `engine/Carbon.Progression`, and server orchestration lives in `server/Carbon.Application/World/Progression`.

---

## 1. Uncapped Power (`SM`) & Potential (`TN`)

Players do not have a fixed `1..99` character level or equip/craft `requiredLevel` locks:

- **Power (`SM`)**: Cumulative 64-bit (`ulong`, starting at `100`) combat mastery score. Determines the character's **Dark Fantasy Power Realm**, unlocks higher attribute step caps and skill ranks, and maps to an equivalent monster stage (`PowerStageCurve.GetEquivalentStage`) for anti-farm gray-mob checks, loot keep penalties, and death gold floors.
- **Potential (`TN`)**: Spendable 64-bit (`ulong`, starting at `0`) growth currency. Every grant of `SM` grants the same `TN` (`PowerAwardService.Grant`): damaging hits and killing blows, gathering, crafting, quests and world boss shares. Spent on the **direct attributes** (`AllocatePoint`) and **timed skill training** (`StartSkillTraining`, `SkipSkillTraining` and `CancelSkillTraining`).
- **Open-Ended Equipment & Crafting**: Equippable gear and crafting stations impose **no player level gate**; progression is driven by biome exploration, material gathering, forging (up to `ItemEnhancementPolicy.MaxUpgradeLevel`), and enchanting.

### Per-Hit & Kill Reward Formula

Each spawned monster holds a finite `KillRewardPool` sized from its scaled max health, monster level, rank, and day/night state:

```
basePool   = max(minXp, maxHealthFactor × monsterMaxHp + levelFactor × monsterLevel) × nightMultiplier (night only)
rankedPool = basePool × experienceMultiplier of the rank
reward     = rankedPool × levelDifference(monsterLevel − playerEquivalentStage) × farStages(min(monsterLevel, playerEquivalentStage))
```

- The factors are in `progression.json:experience.kill`, the rank multipliers in `spawning.json:ranks.tiers.experienceMultiplier`. A blood moon night pays `spawning.json:bloodMoon.experienceMultiplier` in place of the night multiplier.
- Damaging hits drain a proportional slice of `rankedPool` (`KillReward.ComputeHitReward`), and the killing blow drains the remaining pool, so a regenerating target cannot be over-farmed. A [party](../social/party.md) splits it.
- `levelDifference` (`progression.json:experience.kill.levelDifference`): a monster a little below the player pays in full, one further below pays less per stage, down to nothing on non-lethal pokes (a kill still pays at least 1), and one above pays a capped bonus.
- `farStages`: far out, the reward grows with each stage, compounded (`progression.json:experience.kill.farStages`, [ADR-186](../adr/ADR-186-the-long-way-up.md)). How many hours the Power Realms take is in the [balance report](../balance/balance-report.md).

---

## 2. Dark Fantasy Power Realms

Crossing a realm threshold (`PowerRealmConfig.CrossedRealm`) triggers breakthrough banners, audio cues, overhead `[Realm Title] Name` nameplates (toggleable via `DisplaySettings.ShowRealmTitles`), and raises per-attribute step caps.

The realms are `progression.json:powerRealms.tiers`: each has a code, the `SM` it starts at, and one step cap for core attributes and one for special attributes. A cap of `0` is no limit.

---

## 3. Direct Attributes & `TN` Cost Curves

Every attribute maps to combat or mobility stats (`PrimaryAttributeId`). Step `n` (`0`-indexed) costs `baseCost + linearCost × n + quadraticCost × n²` `TN` (evaluated with overflow-safe `UInt128` arithmetic for batch allocations). `progression.json:attributeCosts` must list the curve of every attribute and `progression.json:powerRealms.tiers` at least one realm; no default in code replaces a missing one.

`progression.json:attributes` says what one step gives. **Core** attributes (health, mana, attack, spell power, defense, magic resist) stop only at the realm's core cap. **Special** attributes (stamina, critical, agility) also have a hard cap, `maxSteps` on their curve, and stop at the lower of that and the realm's special cap.

### Attribute Respec (`marrow_cleansing_elixir`, [ADR-081](../adr/ADR-081-tier-weapon-wear-band-upgrade-income-and-potential-respec.md))

Consuming **Marrow-Cleansing Elixir** (*Tẩy Tủy Đan*, `marrow_cleansing_elixir`; crafted at an Alchemy Bench via `refine_marrow_cleansing_elixir`, looted from Boss Crypt wardens and some lair bosses (`loot.json:tables`), won on the lucky wheel (`lucky_wheel.json`), or bought at `scroll_merchant` for Diamonds (`traders.json:profiles.entries.diamondPrice`)) — either from the hotbar or via the **Respec** confirmation dialog on the character sheet (`ResetAttributes` `0x40A4`) — resets all direct attributes to `0` and refunds **100% of spent `Potential (TN)`** (`AttributeSteps.ComputeTotalSpentPotential`). `Power (SM)`, the Power Realm, learned `SkillRanks`, the equipped skill slots, and active `TrainingSkillId` are preserved; `Health`, `Mana`, and `Stamina` clamp cleanly to the updated maxima, and attempts with no allocated steps are refused without consuming an item.

---

The character sheet shows each attribute's points of the realm's cap, what a point gives, and the price; its tips quote the mitigation curves and caps of this file, so no number of them stands in client code or in a language file ([the sheet](../art/hud-ui.md#the-character-sheet)). Players read `TN` as Potential and `SM` as Power wherever there is room.

## 4. Base Stats, Derived Stats & Combat Math

`stat = base + raceModifiers + Σ(steps × perStep) + gear`. The bases are `progression.json:baseStats`; critical chance, critical damage, attack speed and move speed are capped by `progression.json:caps`.

- **Gear**: equipped armor also adds a share of its Defense to Magic Resist (`progression.json:armorMagicResistFraction`). Staves (`MagicFocus`) scale with Spell Power.
- **Critical chance** is one roll. Melee crits require an optimal swing. A melee swing adds blade or unarmed mastery to the derived chance and the cap holds for the sum; the bonus of a higher skill tier (`SkillStrikePower.CritBonus`) comes on top of the cap.
- **Attack speed** divides the base swing interval (`SwingInterval.Ticks`) and counts below a whole tick: the part of a tick a swing cooldown cannot hold goes to the next swing, so the average interval keeps the speed. An attack that arrives shortly before the end of the cooldown (`AttackInputBuffer.Seconds`) waits for it, so a held button swings at that interval.
- **Physical & Magical Mitigation**: `reduction = min(cap, rating / (rating + k + perAttackerLevel × attackerLevel))`; `damage = max(1, raw × (1 − reduction))` (`progression.json:mitigation`). Monsters with `Spell` attacks deal magical damage on `Spell` and `Projectile` hits.
- **Evasion**: the dodge chance follows the same curve on the evasion rating (`progression.json:mitigation.evasion`).
- **Regeneration**: a flat amount plus a fraction of the maximum per second (`progression.json:baseStats`, `progression.json:healthRegenMaxHealthFraction`, `progression.json:manaRegenMaxManaFraction`). Health regenerates out of combat only.

### Armor set bonuses ([ADR-087](../adr/ADR-087-armour-set-bonuses.md), [ADR-098](../adr/ADR-098-armour-set-values.md))

The head, chest, legs and feet pieces of one theme form a set. Members and bonuses are data (`item_sets.json:sets`, synced to clients). A set lists a bonus for each number of worn pieces it rewards, and the higher one adds to the lower.

A set percent adds to the enchant percent of the same kind before it applies, and the usual caps still hold. Armor percent raises the defense of the worn armor and accessories; max HP and MP percent raise the total. Enhancement does not raise a bonus. A piece counts while it is worn, so a broken piece stops counting. The tooltip names the set, counts the worn pieces, highlights the reached bonuses and lists what equipping the item would gain or lose. No bonus raises a tier's kill speed or survivability past the limit `ArmourSetBalanceTests` sets for the balance simulation ([ADR-098](../adr/ADR-098-armour-set-values.md)).

---

## 5. Timed Skill Mastery & Diamond Tome Shop

Skills, active and passive, advance rank by rank (`Cấp`, up to `maxRank` in `skills.json:skills`). Skill points are not spent directly (`OpStatus.Forbidden`); skills are learned and upgraded through two server-authoritative paths. A character who is rooted or stunned cannot use a dash skill, and the refused press spends nothing; other skills work while rooted.

1. **Timed NPC Training (`SkillTrainingService`)**: At any `SkillMaster` NPC (`scroll_merchant`, in Skyhaven and Overworld villages), a character may train one skill rank at a time by meeting `RequiredPower` and spending `PotentialCost`. Wall-clock `TrainingFinishUtcMs` continues advancing offline and can be completed early with Diamonds (`SkillTrainingOp.SkipWithDiamonds`). In a singleplayer world (`SingleplayerMode`), each kill of a monster within five stages of the character shortens the running training (`singleplayerKillSeconds`, scaled by `singleplayerKillEliteFactor`, `singleplayerKillBossFactor`, and `singleplayerKillWorldBossFactor` in `progression.json:skillTraining`). In every mode a claimed bounty can also shorten the running training ([ADR-224](../adr/ADR-224-a-bounty-worth-its-rank.md), `economy.md`).
2. **Instant Multi-Scroll Mastery (`Diamond Tome Shop`)**: `scroll_merchant` operates a Diamond-only (`CurrencyKind.Diamond`) Tome Shop stocking the skill scrolls. Consuming the matching scrolls of the next rank while meeting `RequiredPower` upgrades the skill by `+1` rank immediately.

A finished training is announced once, also at the next login: the server only clears it, so the client keeps the training it last saw running in its heroes.ini (the key training.<character id>) and tells its end by the skill's rank. A cancelled one says nothing.

`progression.json:skillTraining.ranks` says what each rank asks: Power, Potential, training time, the most Diamonds a skip costs, and the scrolls. A harder skill (`trainingTier` in `skills.json:skills`) multiplies all of these but the scrolls (`progression.json:skillTraining.tierMultipliers`).

**Passive mastery damage** is `1 + rank × damageBonusRatioPerRank` of its entry in [`skills.json`](../../resources/config/skills.json) (`SkillMasteryPolicy.DamageMultiplier`). The masteries' crit, mana, projectile speed and harvest bonuses are fixed in `SkillMasteryPolicy`.

**Cooldowns outlive leaving.** A relog, portal, waystone or recall keeps the running skill and potion cooldowns, less the time away. The server holds them in memory only and forgets a character once all of theirs are over, so a restart clears them.

---

## 6. Unlimited Monster Scaling

Monster levels grow as players venture deeper from `(0, 0)` (`spawning.json:level`). `spawning.json:statCurves` grows their health, damage, armor and speed with the level, each up to its `maxMultiplier`. A monster whose `maxLevel` reaches `MonsterDefinition.OpenEndedLevel` has no upper end, and so has such a loot entry (`LootEntry.AllowsLevel`).
