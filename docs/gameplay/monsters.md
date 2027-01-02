# Monsters, Difficulty Scaling & Attack Kinds

Server-authoritative, data-driven creatures (`engine/Carbon.Creatures`, `engine/Carbon.Combat/Attacks`). Config: `resources/config/monsters.json` and `resources/config/spawning.json`. Durations are in world **ticks** (`FixedTickClock.WorldTickRate`); distances are in **world units** (32 units = 1 tile).

## 1. Simulation Pipeline

| Phase | System | Role |
| :--- | :--- | :--- |
| PreUpdate | `AiBehaviorSystem` (`Carbon.AI`) | `Idle/Patrol → Chase → Attack → Flee → ReturnHome` (leash). |
| PreUpdate | `MonsterBrainSystem` | Picks attack profiles and tactical positioning (kite, surround, hold; [monster-ai.md](monster-ai.md)). |
| PreUpdate | `AttackSystem` | Steps 4-phase attack timeline, lunge/leap velocity, melee arcs, and projectiles. |
| PostUpdate | `MonsterSpawnerSystem` | Keeps a budget of biome-, cavern- and water-aware monsters around players (§5). |
| PostUpdate | `BossLairSystem` | Spawns/despawns abyssal `bossLairs` ([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)), regional `landBossLairs` ([ADR-048](../adr/ADR-048-race-skills-visual-evolution-and-elite-tiers.md)), and cavern boss crypts ([ADR-077](../adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md)). |

Rewards combine `lootTableId` in `loot.json` ([economy.md](economy.md)) with finite per-monster `ExperiencePool` `SM`/`TN` pools ([progression.md](progression.md) §1). Monster armor mitigates player strikes via `100 / (100 + armor)`.

**A death counts however it came**: a swing, a shot, a bleed or a trap all give the same loot, experience, quest, bounty, codex and achievement progress, fill a dead warden's chest and count a treasure guard as beaten. The kill goes to the last player who hurt the monster and is still in the world (`RecentHurtersComponent.Capacity` of them are remembered). With nobody to credit the death still counts for the crypt and the treasure hunt, and drops and pays nothing. A monster that despawns, leaves with the weather or goes when a hunt ends has not died.

## 2. Creature Roster (`monsters.json`)

`monsters.json:monsters` lists every species with its habitat levels, behaviour, attacks and loot table. There are
starters, tanks, casters, ranged kiters, leapers and packs; water species by depth
([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)) and cavern species of their own
([ADR-076](../adr/ADR-076-procedural-cave-entrances-and-underground-caverns.md)). Which species lives in which biome or
water depth is in `spawning.json:spawnTables` and `spawning.json:waterSpawnTables`.

`SkyAbyss` (the void surrounding the Skyhaven TownHub sanctuary) is intentionally monster-free (`MonsterCatalog_SkyAbyss_IsMonsterFree`).

### The underworld

A monster under the mines is `spawning.json:underworld.levelOffset` levels above the surface at the same tile, in the
choice of its species as in its numbers, and a kill there pays `experienceMultiplier` times the experience
([ADR-227](../adr/ADR-227-a-world-under-the-mines.md)). There is no blood moon and the lakes hold no sea creature. Eight species live
there, two a region, and nowhere else. A bounty board asks for them from Platinum up.

The Magma Tortoise is born only in a lake of lava of the Sea of Fire (`spawning.json:underworld.lake`): at least `shoreTiles` tiles from
any shore, and no nearer another than `apartDistance`. It lies there with the two cones of its shell showing and now and
then a bubble. A player who wades within its aggro range wakes it, or a blow; walking the shore does not. It follows out
of the lava only as far as its leash, goes back, hides again and heals as any monster that goes home.

Both beasts of the Sea of Fire swim in lava rather than walk on it: nothing under the surface is seen, by the shore they
stand higher step by step, and the dead sink. What they drop there lies on the nearest ground.

| Region | Species | Fight | Material |
| :--- | :--- | :--- | :--- |
| `GlowcapForest` | Glowcap Brute | slam that stuns | glowcap |
| `GlowcapForest` | Spore Drifter | poison shot from afar | swamp toxin |
| `SunlessShore` | Gloom Snapper | lies hidden, then a slowing bite | crab shell |
| `SunlessShore` | Pale Wader | narrow thrust that makes bleed | storm feather |
| `CrystalForest` | Shard Stag | leap that makes bleed | rough gem |
| `CrystalForest` | Prism Weaver | shot from afar that weakens | silk thread |
| `SeaOfFire` | Magma Tortoise | lies under the lava; slam that burns | salamander scale |
| `SeaOfFire` | Kiln Hound | leap that burns | hound fang |

![Glowcap Brute: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_glowcap_brute.png)
![Spore Drifter: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_spore_drifter.png)
![Gloom Snapper: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_gloom_snapper.png)
![Pale Wader: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_pale_wader.png)
![Shard Stag: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_shard_stag.png)
![Prism Weaver: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_prism_weaver.png)
![Magma Tortoise: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_magma_tortoise.png)
![Kiln Hound: walk, blow and death beside the hero](../screenshots/461-what-lives-in-the-deep/underworld_kiln_hound.png)
![The Magma Tortoise and the Kiln Hound in lava, lit: hidden, coming up, slam, gliding, climbing out, death](../screenshots/461-what-lives-in-the-deep/underworld_lava_beasts.png)

![The Magma Tortoise up close: gliding and about to slam](../screenshots/461-what-lives-in-the-deep/underworld_lava_beasts_close.png)

![The hero, the Magma Tortoise and the Kiln Hound in the same lava](../screenshots/461-what-lives-in-the-deep/underworld_lava_together.png)

Lava hides what is in it; water is seen through, and what stands in it looks as it did:

![The hero and a slime in water, before and after the lava's curved line: the same](../screenshots/461-what-lives-in-the-deep/water_before_after.png)

### World, Abyss & Crypt Bosses

Every boss (`isBoss`) scales across open stages, tells a heavy hit long enough to react (`WorldBossTests` holds the
wind-up), enrages below `BossEnrage.HealthFraction` of its health (the art turns to its rage look, `RigOverlay.Rage`),
and drops boss catalysts and trophies. Bosses wait in lairs of their own: the deep ocean (`spawning.json:bossLairs`),
a region of land (`spawning.json:landBossLairs`) or a Boss Crypt under the ground (`spawning.json:cavernBossLairs`,
[ADR-077](../adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md)). Some call more monsters or
heal in later phases. Minions a boss or monster calls stand only where their own species can, and join the fight against
the caller's target.

Each boss also has one signature item of its own ([economy.md](economy.md#boss-signature-items)).

A land boss never rises inside what players built: before each rise its lair is asked again, takes another place of its area when the old one is taken, and waits when there is none.

The **keeper of the Root Fire** lairs under the ground (`spawning.json:underworld.bossLair`), one to a wide stretch of
the underworld, in the hub of a cave cell that has no way up and stands far from every shaft
([`UnderworldLairs`](../../engine/Carbon.Maps/Underworld/UnderworldLairs.cs)). The server looks for a lair with its
terrain workers, never on the tick. It rises ten levels above the ground around it. Each of its blows is raised long
enough to step out of; its spells leave the ground burning for some seconds, wider once it is wounded, and near death it
strikes harder still. It keeps to its yard, which reaches 10
tiles from the middle of the lair (21 across): whoever passes along a way at the edge of it does not wake the keeper, and
it follows nobody out. Your map marks the lair once you have seen the keeper, and the codex has a page for the keeper and
one for the lair. When the keeper falls its fire goes out, and one last ember with it. No torch is counted on at a lair: the keeper's own fire lights it, and runs into the ground a blow will reach.

![The keeper's sweep, slam and ring of fire beside a hero](../screenshots/473-the-keeper-of-the-root-fire/keeper_attacks_1.png)
![The wider fire of the second phase and the slam in rage](../screenshots/473-the-keeper-of-the-root-fire/keeper_attacks_2.png)
![The keeper falls](../screenshots/473-the-keeper-of-the-root-fire/keeper_death.png)

When the crypt warden dies, its emptied chest can fill again ([travel-and-shrines.md](../world/travel-and-shrines.md)).

Some ground species also appear on a schedule for everyone to fight ([world-boss.md](world-boss.md)).

Some common land species can be tamed into pets; see [pets.md](pets.md).

A cave holds the cavern species, and its [kind of mine](../world/mines.md) weighs some of them, and a few species of the land above, up (`mines.json:kinds`).

## 3. Attack Timeline & Wire Contract (`EntityAttackPhaseEvent`, `0x4841`)

Every attack steps `Windup → Travel → Active → Recovery` (0-tick phases skipped); **damage resolves only in `Active`**. It strikes in one of five ways, told apart by what is sent ([ADR-158](../adr/ADR-158-a-blow-is-told-before-it-lands.md)):

| Way | Attack | Ground mark | Its aim | Body clip |
| :--- | :--- | :--- | :--- | :--- |
| Swing | `Melee` | Wedge before the body; lunges | Follows for the first part of the wind-up (`MeleeAttackRule`) | `attack` or the rig's `meleeClip` |
| Slam | `Melee`, half angle 180° | Circle round the body with cracks | No side; never follows | `attack_slam` |
| Shot | `Projectile` | Line, or a fan with its outer lines | Follows longer than a swing (`ProjectileAttackRule`) | `attack_bow` or `attack_cast` |
| Spell | `Spell` (`Circle` / `Cone`) | Marked circle with a rune, or a cone from the caster | Marked at the start | `attack_spell` |
| Leap | `Leap` | Circle where it lands | Clamped landing target, then airborne travel | `attack_leap` |

A slam, a spell and a leap can be walked out of, and a heavy swing sprinted out of, by a hero who reacts in good time to the last word about its place. A slam counts as a blow of the body, so armour stops it.

A shot hits the first living body on its path. What it does is fixed when it is fired (kind of damage, level, effect and the word in the death message), so it lands the same when the shooter has died meanwhile. A player's swing reaches nothing behind something solid, monster or duel opponent, and costs nothing for it.

A danger zone is read the same way for every attack: the fill meets the dashed rim at the hit, the rim turns pale just before (`AttackTelegraphRenderer.WarningSeconds`), and the zone flashes white as the strike lands ([graphics-quality.md](../art/graphics-quality.md)). Its colour is the element of the attack's sheet (`visualVfxId`), and the shot a monster throws is its `projectileVisual` in the [table of shots](../art/combat-animation.md#312-shots).

`AttackPhaseChangedEvent` broadcasts on phase transitions, when an aim that followed locks, and on interrupts (`Phase = None`); the client (`MonsterAttackAnimator`, `AttackTelegraphRenderer`, `StrikeBurstRenderer`) interpolates locally without per-tick packets ([ADR-013](../adr/ADR-013-entity-attack-phase-packet.md)).

## 4. Unlimited Stage Scaling, Ranks & Lunar Events (`spawning.json`)

- **Distance-to-stage curve ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md))**: the stage rises smoothly with the distance from the start, band by band, and goes on far past the last band (`spawning.json:level`). A species whose `maxLevel` in `monsters.json` is left out, or is `MonsterDefinition.OpenEndedLevel` or more, has no cap below `spawning.json:level.maxLevel`, while low-tier biome fauna keep regional caps.
- **Stat curves**: `min(cap, (1 + perLevel × (level - 1)) ^ exponent)` with high safety caps (`spawning.json:statCurves`).
- **Night & Blood Moon ([ADR-068](../adr/ADR-068-lunar-cycle-night-darkness-and-blood-moon.md))**: night (`spawning.json:night`) makes monsters stronger, more numerous and more often elite, using the `nightWeight` rosters. A **Blood Moon** night (`spawning.json:bloodMoon`) adds to that and pays more experience and loot.
- **Ranks & Champion affixes ([ADR-048](../adr/ADR-048-race-skills-visual-evolution-and-elite-tiers.md))**: `Normal → Veteran → Elite → Champion → Mythic → Boss` scale stats, `ExperiencePool` (`SM`/`TN`), and bonus loot rolls. The top ranks also roll server-only `MonsterComponent.AffixMask` affixes (vampiric, frenzied, stoneskin, venomous; `spawning.json:ranks`).
- **Rank and rage look**: worn on the body, not around it. The outline is inked blue (veteran), amber (elite), violet (champion) or crimson (mythic); elites keep the crown, champions grow two horns and mythics carry a ring of shards (no event hat on elite and above, `RigRankLook.IsRankMarked`). Phase two turns eyes and cores amber, rage turns them red and adds cracks, spines and small flames at the feet (rig `phasePalettes`, see `resources/art/README.md`). A boss keeps its rage look while it falls, without flames. The Low preset shows a phase by colours only and a rank by the outline and the elite crown, with neither flames, horns nor shards.

## 5. Where and when monsters appear ([ADR-118](../adr/ADR-118-monster-spawning-by-budget.md))

The numbers are fields of `spawning.json`; `spawning.json:dungeon` overrides the budget, pace, pack and cave exit fields in caverns.

- **Budget** (`spawning.json:playerBudget`): the wandering monsters within `spawning.json:spawnRadius` of a player. A monster counts for every player within that radius. Each further player in the area adds `spawning.json:groupBudgetShare` of a budget, up to `spawning.json:groupBudgetMaxMultiplier`. A budget of zero means no wandering monsters.
- **World total** (`spawning.json:worldBudget`): when the budgets together ask for more (a shared area counts once), every budget is scaled by the same factor, however late a player arrived, and monsters over it leave unseen. Zero means no total.
- **Place**: within the spawn radius, outside a square (`SpawningConfig.SentHalfExtent`) around every player, which holds everything the server sends them. The first fill after a player enters a world places what is missing at once, and there `spawning.json:firstFillMinDistance` is enough. A pack mate obeys the same rule.
- **Pace** (`spawning.json:fillHalfTicks`): an empty area fills fast at first and slows as it fills. Killed monsters are owed to the players around them (at most their budget). Each player may replace `spawning.json:refillBurst` of them at the fill pace, and earns further replacements at `spawning.json:refillPerMinute`, saving at most a burst. What was never killed needs no replacement right. The debt stays on the ground where it was made: walking out of the spawn radius or leaving the world does not clear it, it is repaid at the refill rate, and whoever stands there next inherits it.
- **Motherlode packs** (`spawning.json:motherlodePack`, [mines.md](../world/mines.md)): a stage that wakes them brings a pack of the mine's own species from a dark place at least 12 tiles from the mass, sized by the players who took part. It counts against the world total.
- **Light**: no wandering monster appears in the light of a structure with `lightRadius` in `structures.json`: a campfire, lanterns, torches, a fireplace, a chandelier, and a furnace while it burns. Hand-held lights do not count. Monsters may still walk in.
- **Day and night**: a species with day weight 0 in a spawn table appears only at night (in caverns too, by that table) and leaves at dawn, unseen. No shipped entry has day weight 0.
- **Outposts**: no wandering monster appears inside one, held or freed. Its garrison is placed by the outpost itself and follows none of this ([outposts](../world/outposts.md)).
- **Leaving**: a monster nobody sees, not fighting and not damaged within `spawning.json:despawnHurtGraceTicks`, leaves at once beyond `spawning.json:despawnFarDistance` of every player, and at random beyond `spawning.json:despawnNearDistance`, after `spawning.json:despawnMeanTicks` on average. Monsters another one called leave the same way and count for no budget. Bosses, the event boss, treasure guards, and tower, rift and battle monsters are placed elsewhere and follow none of this.
- **Resting**: a wandering monster farther from every player than the square they are sent, its night detection range and `WanderingMonsters.WakeMargin` does not think, move or collide until a player comes near or something hits it. One that fights, was damaged lately, walks home, was called or carries a timed effect never rests.
