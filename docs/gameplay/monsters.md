# Monsters, Difficulty Scaling & Attack Kinds

Server-authoritative, data-driven creatures (`engine/Carbon.Creatures`, `engine/Carbon.Combat/Attacks`). Config: `resources/config/monsters.json` and `resources/config/spawning.json`. The world runs 30 ticks a second and durations are in those **ticks**; distances are in **world units** (`32` units = `1` tile).

## 1. Simulation Pipeline

| Phase | System | Role |
| :--- | :--- | :--- |
| PreUpdate | `AiBehaviorSystem` (`Carbon.AI`) | `Idle/Patrol → Chase → Attack → Flee → ReturnHome` (leash). |
| PreUpdate | `MonsterBrainSystem` | Picks attack profiles and tactical positioning (kite, surround, hold; [monster-ai.md](monster-ai.md)). |
| PreUpdate | `AttackSystem` | Steps 4-phase attack timeline, lunge/leap velocity, melee arcs, and projectiles. |
| PostUpdate | `MonsterSpawnerSystem` | Keeps a budget of biome-, cavern- and water-aware monsters around players (§5). |
| PostUpdate | `BossLairSystem` | Spawns/despawns abyssal `bossLairs` ([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)), regional `landBossLairs` ([ADR-048](../adr/ADR-048-race-skills-visual-evolution-and-elite-tiers.md)), and cavern boss crypts ([ADR-077](../adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md)). |

Rewards combine `lootTableId` in `loot.json` ([economy.md](economy.md)) with finite per-monster `ExperiencePool` `SM`/`TN` pools ([progression.md](progression.md) §2). Monster armor mitigates player strikes via `100 / (100 + armor)`.

**A death counts however it came**: a swing, a shot, a bleed or a trap all give the same loot, experience, quest, bounty, codex and achievement progress, fill a dead warden's chest and count a treasure guard as beaten. The kill goes to the last player who hurt the monster and is still in the world (the last four are remembered). With nobody to credit the death still counts for the crypt and the treasure hunt, and drops and pays nothing. A monster that despawns, leaves with the weather or goes when a hunt ends has not died.

## 2. Creature Roster (`monsters.json`, IDs `101..145`)

### Land, Water & Cavern Species

| Species (`archetypeId`) | Habitat / Biomes | Role & Signature Mechanics | Key Drops |
| :--- | :--- | :--- | :--- |
| `wild_slime` (101) / `slime_king` (109, elite) | All overworld & cavern | Starter brawler | `slime_gel`, `slime_core` |
| `rock_golem` (102) | Desert, Mesa, Cavern | Slam tank | `stone_chunk`, `iron_ore`, `stone_core` |
| `frost_wolf` (103) | Tundra, Alpine | Leap pounce + bite, low-HP flee | `wolf_pelt`, `wolf_fang` |
| `ash_wraith` (104) | Volcanic, Cavern | Pack caster (circle spell + dark bolt) | `ectoplasm`, `ash_essence`, `arcane_dust` |
| `skeleton_archer` (105) | Beach, Plains, Forest, Desert, Cavern | Ranged kiter (bow shot + bash) | `bone`, `bone_shard`, `bone_dust` |
| `orc_shaman` (106) / `orc_warlord` (108, elite) | Savanna, Swamp, Jungle | Caster / heavy brawler | `orc_tusk`, `crude_iron`, `beast_pelt` |
| `crimson_demon` (107) | Desert, Mesa, Volcanic (open scaling) | Endgame leap + cleave brawler | `ember_shard`, `demon_ember`, `demon_horn` |
| `shore_crab`, `piranha_slime`, `drift_jelly`, `abyss_eel` (110–113) | Water (`Shore → Abyss`) | Depth-tiered aquatic fauna ([ADR-032](../adr/ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)) | `crab_shell`, `mana_crystal`, `eel_skin` |
| `death_knight` (117) | Forest, Savanna, Swamp, Desert, Tundra, Volcanic | Slime-pack ally; healing frost nova + cleave | `bone`, `bone_shard`, `rough_gem` |
| `thornback_boar` (118) | Beach, Plains, Forest, Savanna | Charge leap + bleeding gore | `boar_hide`, `boar_tusk` |
| `moss_warden` (119) | Ancient Forest, Blossom Woods | Slowing root-slam tank | `heartwood`, `amber_sap` |
| `bog_lurker` (120) | Misty Swamp | Pack ambusher; leap + poisoned bite | `lurker_hide`, `swamp_toxin` |
| `dune_scorpion` (121) | Dune Desert, Red Mesa, Cavern | Ranged poison bolt + sting | `chitin_plate`, `scorpion_venom` |
| `shade_panther` (122) | Tropical Jungle (open scaling) | Bleeding double claw, flees at 25% HP | `shade_pelt`, `panther_claw`, `blood_vial` |
| `bloom_moth` (123) | Blossom Woods, Jungle | Slowing spore cone + dust bolt | `moth_dust`, `silk_thread` |
| `cinder_salamander` (124) | Red Mesa, Volcanic, Cavern (open scaling) | Burning flame cone + tail whip | `salamander_scale`, `cinder_gland`, `ember_shard` |
| `storm_harpy` (125) | Tundra, Alpine, Rocky Coast (open scaling) | Feather volley + dive leap kiter | `storm_feather`, `harpy_talon` |
| `tide_reaver` (129) | Beach, Rocky Coast | Surrounding pack; leap + bleeding cleave | `reaver_shell`, `leather` |
| `sand_crawler_hatchling` (130) | Beach, Dune Desert | Fast slowing swarm pack | `slime_gel`, `slime_core` |
| `plains_stalker_hound` (131) | Lush Plains, Savanna | Pack leap + bleeding bite | `hound_fang`, `beast_pelt` |
| `gnoll_raider` (132) / `gnoll_trapper` (133) | Savanna | Coordinated melee + slowing 3-bolt warband | `gnoll_hide`, `beast_pelt` |
| `dust_djinn` (134) | Dune Desert (open scaling) | Blindness/burning sand cone caster | `djinn_ember`, `arcane_dust` |
| `sand_wyrm` (135) | Dune Desert, Red Mesa (open scaling) | Short-aggro heavy poison leap ambusher | `wyrm_scale`, `chitin_plate` |
| `tundra_yeti` (136) | Frozen Tundra, Alpine Peaks | Frostbite/stun slam brute | `yeti_fur`, `beast_pelt` |
| `reef_siren` (137) | Medium–Deep Water (open scaling) | Weakness/slow song cone caster | `siren_scale`, `ectoplasm` |
| `blood_bat` (141) | Subterranean Cavern ([ADR-076](../adr/ADR-076-procedural-cave-entrances-and-underground-caverns.md)) | Fast bleeding cavern swarm | `shade_pelt`, `blood_vial` |
| `crypt_spider` (142) | Subterranean Cavern | Web slow + poison fang ambusher | `silk_thread`, `chitin_plate` |
| `bone_stalker` (143) | Subterranean Cavern (open scaling) | Undead leap + bleeding slash hunter | `bone`, `bone_shard`, `bone_dust` |
| `abyss_gazer` (144) | Subterranean Cavern (open scaling) | Blindness/arcane beam cavern caster | `ectoplasm`, `mana_crystal`, `arcane_dust` |

`SkyAbyss` (the void surrounding the Skyhaven TownHub sanctuary) is intentionally monster-free (`MonsterCatalog_SkyAbyss_IsMonsterFree`).

### World, Abyss & Crypt Bosses

All bosses (`isBoss: true`) scale across open stages, enforce `≥ 18` windup ticks on heavy hits (`damageMultiplier ≥ 2`), enrage below `45%` HP (`BossEnrage.HealthFraction`; the art turns to its rage look, `RigOverlay.Rage`), and drop boss catalysts/trophies. Minions a boss or monster calls stand only where their own species can, and join the fight against the caller's target:

| Boss (`archetypeId`) | Lair / Domain | Key Mechanics & Phases | Unique Catalyst / Trophy |
| :--- | :--- | :--- | :--- |
| `abyss_leviathan` (114) | Deep Ocean Abyss (`bossLairs`) | Tidal crush, abyssal lunge, 240° tail sweep | `leviathan_scale`, `slime_core`, scrolls |
| `crimson_overlord` (115) | Volcanic Ashland, Red Mesa | Heavy volcanic cleave + slam | `overlord_horn`, `demon_ember` |
| `glacial_titan` (116) | Frozen Tundra, Alpine Peaks | Frost nova + crushing slam | `frost_heart`, scrolls |
| `elder_rootwarden` (126) | Ancient Forest, Blossom Woods | Root Eruption (`slowed`), 5-thorn volley (`<75%` HP), stun stomp | `rootwarden_heart` (Tier 5 +7..+10 & gear) |
| `mire_matriarch` (127) | Misty Swamp, Tropical Jungle | Healing Bile Geyser (`<50%` HP), Toxic Breath, Belly Flop, Tongue Lash | `matriarch_gland` (Tier 4 +7..+10 & Tier 6 mantle) |
| `tempest_roc` (128) | Alpine Peaks | Aerial-only circle spells, 7-feather barrage, stun Thunder Dive | `tempest_plume` (Tier 6 +7..+10 & circlet/cleaver) |
| `sun_scarab_pharaoh` (138) | Dune Desert, Savanna | Poison sand cone; `≤70%` summons 3 `dune_scorpion`; `≤45%` Solar Flare heal | `pharaoh_ankh` |
| `tidecaller_hydra` (139) | Beach Sand, Lush Plains | Water-jet cone, triple bite; `≤60%` summons 2 `tide_reaver`; `≤40%` Maelstrom | `hydra_fang` |
| `gnoll_warchief` (140) | Savanna | Leap/cleave; `≤75%` summons 2 `gnoll_raider`; `≤40%` summons 2 `gnoll_trapper` | `warchief_banner` |
| `crypt_warden` (145) | Subterranean Boss Crypt ([ADR-077](../adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md)) | Necrotic crypt guardian guarding Boss Crypt Chests | `warden_sigil`, gems, boss loot |

Each boss also has one signature item of its own ([economy.md](economy.md#boss-signature-items)).

A land boss never rises inside what players built: before each rise its lair is asked again, takes another place of its area when the old one is taken, and waits when there is none.

When the crypt warden dies, its emptied chest can fill again ([travel-and-shrines.md](../world/travel-and-shrines.md)).

Eight of the ground species also appear on a schedule for everyone to fight ([world-boss.md](world-boss.md)).

Six of the common land species can be tamed into pets; see [pets.md](pets.md).

## 3. Attack Timeline & Wire Contract (`EntityAttackPhase`, `0x4841`)

Every attack steps `Windup → Travel → Active → Recovery` (0-tick phases skipped); **damage resolves only in `Active`**. It strikes in one of five ways, told apart by what is sent ([ADR-158](../adr/ADR-158-a-blow-is-told-before-it-lands.md)):

| Way | Attack | Ground mark | Its aim | Body clip |
| :--- | :--- | :--- | :--- | :--- |
| Swing | `Melee` | Wedge before the body; lunges | Follows for 60 % of the wind-up | `attack` or the rig's `meleeClip` |
| Slam | `Melee`, half angle 180° | Circle round the body with cracks | No side; never follows | `attack_slam` |
| Shot | `Projectile` | Line, or a fan with its outer lines | Follows for 80 % | `attack_bow` or `attack_cast` |
| Spell | `Spell` (`Circle` / `Cone`) | Marked circle with a rune, or a cone from the caster | Marked at the start | `attack_spell` |
| Leap | `Leap` | Circle where it lands | Clamped landing target, then airborne travel | `attack_leap` |

A slam, a spell and a leap can be walked out of, and a heavy swing (multiplier 1.3 or more) sprinted out of, by a hero who starts 0.2 s after the last word about its place. A slam counts as a blow of the body, so armour stops it.

A shot hits the first living body on its path. What it does is fixed when it is fired (kind of damage, level, effect and the word in the death message), so it lands the same when the shooter has died meanwhile. A player's swing reaches nothing behind something solid, monster or duel opponent, and costs nothing for it.

A danger zone is read the same way for every attack: the fill meets the dashed rim at the hit, the rim turns pale for the last 150 ms, and the zone flashes white as the strike lands ([graphics-quality.md](../art/graphics-quality.md)). Its colour is the element of the attack's sheet (`visualVfxId`), and the shot a monster throws is its `projectileVisual` in the [table of shots](../art/combat-animation.md#312-shots).

`AttackPhaseChangedEvent` broadcasts on phase transitions, when an aim that followed locks, and on interrupts (`Phase = None`); the client (`MonsterAttackAnimator`, `AttackTelegraphRenderer`, `StrikeBurstRenderer`) interpolates locally without per-tick packets ([ADR-013](../adr/ADR-013-entity-attack-phase-packet.md)).

## 4. Unlimited Stage Scaling, Ranks & Lunar Events (`spawning.json`)

- **Distance-to-stage curve ([ADR-080](../adr/ADR-080-power-potential-progression-and-timed-skill-mastery.md))**: Smoothstep across `heartland` (`0–200` tiles: `L1→8`), `frontier` (`200–1,000`: `L8→25`), `outer_wilds` (`1,000–2,500`: `L25→50`), `endgame` (`2,500–5,000`: `L50→80`), then `+1` stage per `2,000` units up to **`maxLevel: 65,535`**. Any species with `"maxLevel": 100` in `monsters.json` scales open-endedly across `1..65,535`, while low-tier biome fauna keep regional caps (`14..70`).
- **Stat curves**: `min(cap, (1 + perLevel × (level - 1)) ^ exponent)` with high-ceiling safety caps (`1,000,000,000×` HP, Damage and Armor, `1.3×` Speed).
- **Night & Blood Moon ([ADR-068](../adr/ADR-068-lunar-cycle-night-darkness-and-blood-moon.md))**: Night (`19:00–05:00`) raises HP/damage/armor `×1.3`, the monster budget `×1.5` (Blood Moon `×2`), and elite chance `2% → 12%` using `nightWeight` rosters; periodic **Blood Moon** nights amplify darkness, spawn pressure, and elite/champion encounters.
- **Ranks & Champion affixes ([ADR-048](../adr/ADR-048-race-skills-visual-evolution-and-elite-tiers.md))**: `Normal → Veteran → Elite → Champion → Mythic → Boss` scale stats, `ExperiencePool` (`SM`/`TN`), and bonus loot rolls. `Champion` rolls 1 and `Mythic` rolls 2 server-only `MonsterComponent.AffixMask` affixes (vampiric, frenzied, stoneskin, venomous).
- **Rank and rage look**: worn on the body, not around it. The outline is inked blue (veteran), amber (elite), violet (champion) or crimson (mythic); elites keep the crown, champions grow two horns and mythics carry a ring of shards (no event hat on elite and above, `RigOverlayPainter.IsRankMarked`). Phase two turns eyes and cores amber, rage turns them red and adds cracks, spines and small flames at the feet (rig `phasePalettes`, see `resources/art/README.md`). A boss keeps its rage look while it falls, without flames. The Low preset shows phase and rank by palette and outline only, with neither flames, horns nor shards.

## 5. Where and when monsters appear ([ADR-118](../adr/ADR-118-monster-spawning-by-budget.md))

Numbers are the shipped `spawning.json` fields; `dungeon` overrides the first and the pace fields in caverns.

- **Budget** (`playerBudget` 70, caverns 26): the wandering monsters within `spawnRadius` (1,792 units) of a player. A monster counts for every player within that radius. Each further player in the area adds `groupBudgetShare` (half a budget), up to `groupBudgetMaxMultiplier` (three). `playerBudget: 0` means no wandering monsters.
- **World total** (`worldBudget` 3,000): when the budgets together ask for more (a shared area counts once), every budget is scaled by the same factor, however late a player arrived, and monsters over it leave unseen. 3,000 covers about 42 players standing apart at full budget; with 200 each has about 15. `0` means no total.
- **Place**: within `spawnRadius`, outside a square of 832 units each way around every player, which holds everything the server sends them (768 units plus the 64-unit exit margin). On the first fill after a player enters a world, `firstFillMinDistance` (384) is enough. A pack mate obeys the same rule.
- **Pace** (`fillHalfTicks` 300, caverns 900): an empty area fills to half in about 10 s and slows as it fills. Killed monsters are owed to the players around them (at most their budget). Each player may replace `refillBurst` (20, caverns 8) of them at the fill pace, and earns further replacements at `refillPerMinute` (25, caverns 8), saving at most a burst. What was never killed needs no replacement right. The debt stays on the ground where it was made: walking more than `spawnRadius` away or leaving the world does not clear it, it is repaid at `refillPerMinute`, and whoever stands there next inherits it.
- **Light**: no monster appears in the light of a structure with `lightRadius` in `structures.json`: campfire and lanterns 10 tiles, torches, fireplace and chandelier 8, a furnace 8 while it burns. Hand-held lights do not count. Monsters may still walk in.
- **Day and night**: a species with day weight 0 in a spawn table appears only at night (in caverns too, by that table) and leaves at dawn, unseen. No shipped entry has day weight 0.
- **Leaving**: a monster nobody sees, not fighting and not damaged within `despawnHurtGraceTicks` (20 s), leaves at once beyond `despawnFarDistance` (2,400) of every player, and at random beyond `despawnNearDistance` (1,792, the spawn radius), after `despawnMeanTicks` (30 s) on average. Monsters another one called leave the same way and count for no budget. Bosses, the event boss, treasure guards, and tower, rift and battle monsters are placed elsewhere and follow none of this.
- **Resting**: a wandering monster farther from every player than the square they are sent, its night detection range and 192 units does not think, move or collide until a player comes near or something hits it. One that fights, was damaged lately, walks home, was called or carries a timed effect never rests.
