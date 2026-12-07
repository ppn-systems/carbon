# Monsters, Difficulty Scaling & Attack Kinds

Server-authoritative, data-driven creatures (`engine/Carbon.Creatures`, `engine/Carbon.Combat/Attacks`). Config: `resources/config/monsters.json` and `resources/config/spawning.json`. Durations in **30 Hz ticks**; distances in **world units** (32 units = 1 tile).

## 1. Pipeline

| Phase | System | Role |
| :--- | :--- | :--- |
| PreUpdate | `AiBehaviorSystem` (`Carbon.AI`) | Idle/Patrol → Chase → Attack → Flee → ReturnHome (leash). |
| PreUpdate | `MonsterBrainSystem` | In `Attack`: picks attack profile or positions monster (kite, surround, hold). |
| PreUpdate | `AttackSystem` | Steps 4-phase attack timeline, lunge/leap velocity, hits, projectiles. |
| Physics | `ProjectileSystem` | Swept hit tests (engine-only; server uses replicated projectiles). |
| PostUpdate | `MonsterSpawnerSystem` | Deterministic biome/water-aware spawning around `SpawnAnchorComponent`s. |
| PostUpdate | `BossLairSystem` | Spawns/despawns `bossLairs` (e.g. `abyss_leviathan`) in open abyss cells (ADR-032 D15) and `landBossLairs` in their biomes (ADR-048). |

`AuthoritativeWorld` builds `CreatureContent` from `ConfigRepository.Catalog` (ADR-011). Rewards: `lootTableId` in `loot.json`, kill XP in `progression.json` ([progression.md](progression.md) §5). Monster armor mitigates player hits via `100 / (100 + armor)`.

## 2. Archetypes (`monsters.json`)

| Archetype | ID | Role | Notes |
| :--- | ---: | :--- | :--- |
| `wild_slime` / `slime_king` | 101 / 109 | Brawler | `slime_king` is elite variant |
| `rock_golem` | 102 | Brawler | Heavy overhead slam |
| `frost_wolf` | 103 | Brawler | Leap pounce + bite |
| `ash_wraith` | 104 | Caster (retreat 90) | Circle spell + dark bolt |
| `skeleton_archer` | 105 | Ranged (retreat 110) | Bow shot + bow bash |
| `orc_shaman` / `orc_warlord` | 106 / 108 | Caster (80) / Brawler | `orc_warlord` is elite variant (L20–50) |
| `crimson_demon` | 107 | Brawler | Leap + cleave |
| `shore_crab`, `piranha_slime`, `drift_jelly`, `abyss_eel` | 110–113 | Water (`TerrainMask.WaterBound`) | Spawn by depth tier (Shore → Abyss) |
| `abyss_leviathan` | 114 | Boss brawler (Abyss lair) | Tidal crush, abyssal lunge, 240° tail sweep |
| `crimson_overlord` / `glacial_titan` | 115 / 116 | Boss brawlers (land lairs) | Volcanic/mesa and tundra/peaks lairs (`landBossLairs`) |
| `death_knight` | 117 | Brawler | Slime-pack ally; healing frost nova + cleave |
| `thornback_boar` | 118 | Brawler (L3–22) | Charge leap + bleeding gore; drops `boar_tusk`, `boar_hide` |
| `moss_warden` | 119 | Slow tank (L14–42) | Slowing root-slam circle + branch swipe; `heartwood`, `amber_sap` |
| `bog_lurker` | 120 | Ambusher (L16–46) | Long-range leap + poisoned bite; `lurker_hide`, `swamp_toxin` |
| `dune_scorpion` | 121 | Ranged (retreat 80, L12–44) | Poison venom bolt + sting; `chitin_plate`, `scorpion_venom` |
| `shade_panther` | 122 | Skirmisher (L22–58) | Pounce + bleeding double claw, flees at 25% HP; `shade_pelt`, `panther_claw` |
| `bloom_moth` | 123 | Caster (retreat 70, L8–32) | Slowing spore cone + dust bolt; `moth_dust`, `silk_thread` |
| `cinder_salamander` | 124 | Brawler (L42–85) | Burning flame cone + tail whip; `salamander_scale`, `cinder_gland`, `ember_shard` |
| `storm_harpy` | 125 | Ranged kiter (retreat 100, L36–80) | Feather volley + dive leap; `storm_feather`, `harpy_talon` |
| `tide_reaver` | 129 | Beach pack (L4-24) | Surrounding reaver pack, leap + wide cleave; `reaver_shell` |
| `sand_crawler_hatchling` | 130 | Beach/desert swarm (L1-14) | Fast, fragile swarm pack; slime table |
| `plains_stalker_hound` | 131 | Plains pack (L2-20) | Wolf-like pack, leap + bleeding bite, flees at 25% HP; `hound_fang` |
| `gnoll_raider` | 132 | Savanna warband (L10-40) | Melee pack with leap; `gnoll_hide` |
| `gnoll_trapper` | 133 | Savanna kiter (L12-42) | Same pack, slowing 3-bolt volley, keeps range; gnoll table |
| `dust_djinn` | 134 | Desert caster (L30-70) | Stunning sand cone + bolts, keeps range; `djinn_ember` |
| `sand_wyrm` | 135 | Desert/mesa ambusher (L35-75) | Short aggro, long heavy leap; `wyrm_scale` |
| `tundra_yeti` | 136 | Tundra brute (L25-60) | Slow tank, slowing ground slam; `yeti_fur` |
| `reef_siren` | 137 | Medium-Deep water caster (L15-100) | Slowing song cone + bolts; `siren_scale` |
| `elder_rootwarden` / `mire_matriarch` / `tempest_roc` | 126 / 127 / 128 | Boss brawlers (land lairs) | Forest, swamp/jungle and alpine world bosses (§2.1) |

### 2.1 World bosses (prompt #14)

Three original land bosses, one per region that had none. All are L1–100 (scaled by the level curve like their peers), `isBoss`, summon nothing, and use only existing attack kinds and status effects. Ticks are 30 Hz; every hit with `damageMultiplier` ≥ 2 winds up for ≥ 18 ticks (`WorldBossTests.BossAttacks_BigHits_HaveReadableWindup`).

| Boss | HP / Dmg / Armor / Speed | Lair (`landBossLairs`) | Look |
| :--- | :--- | :--- | :--- |
| `elder_rootwarden` (126) | 3200 / 38 / 32 / 100 | `AncientForest`, `BlossomWoods` (chance 0.38) | Walking tree colossus with a split-bark amber heart and a blossoming canopy |
| `mire_matriarch` (127) | 3000 / 40 / 26 / 108 | `MistySwamp`, `TropicalJungle` (0.38) | Bloated toad-beast with toxin sacs, fangs and a mushroom crown |
| `tempest_roc` (128) | 2600 / 42 / 22 / 140 | `AlpinePeaks` (0.35) | Storm raptor with lightning-streaked wings and a golden crest |

`tempest_roc` lairs only in `AlpinePeaks`: `SkyAbyss` is the monster-free void around the Skyhaven safe zone (see the roster table), so the lair system has no land to place it on. All lairs use the peers' activation radius 1280, respawn 54000, idle despawn 3600 and combat grace 600 ticks.

**Elder Rootwarden** (`attack_spell`, `attack_cast`, `attack_leap`, `attack` clips)

| Attack | Kind | Windup / Cooldown | Dmg × | Area | Effect / VFX |
| :--- | :--- | :--- | ---: | :--- | :--- |
| Root Eruption | Spell Circle, range 0–90 (rings itself) | 36 / 150 | 2.2 | r 86 | `slowed`; `smoke_slam_large` |
| Thorn Volley | Projectile ×5, 50° fan, below 75% HP | 24 / 140 | 1.1 | — | `bleeding`; `spell_poison_large` |
| Stomp | Leap 80–190 | 26 / 165 | 2.0 | r 56 | `stunned`; `shockwave_circle` |
| Bough Sweep | Melee 120° cleave | 20 / 56 | 1.5 | r 62 | `impact_heavy_large` |

**Mire Matriarch** (`attack`, `attack_spell`, `attack_leap` clips; the tongue is the `tail` bone, stretched on `scaleX`)

| Attack | Kind | Windup / Cooldown | Dmg × | Area | Effect / VFX |
| :--- | :--- | :--- | ---: | :--- | :--- |
| Bile Geyser | Spell Circle, below 50% HP, heals 4% | 38 / 300 | 2.2 | r 90 | `poisoned`; `poison_gas_ring` |
| Toxic Breath | Spell Cone 0–150 | 30 / 140 | 2.0 | r 140, 34° | `poisoned`; `poison_gas_burst` |
| Belly Flop | Leap 70–220 | 30 / 170 | 2.2 | r 78 | `slowed`; `acid_pool_loop` |
| Tongue Lash | Melee, long and narrow | 22 / 70 | 1.6 | r 96, 18° | `splatter_acid_large` |

**Tempest Roc** (`attack_spell`, `attack_cast`, `attack_leap`, `attack` clips)

| Attack | Kind | Windup / Cooldown | Dmg × | Area | Effect / VFX |
| :--- | :--- | :--- | ---: | :--- | :--- |
| Storm Call | Spell Circle, below 50% HP, heals 3% | 40 / 320 | 2.4 | r 96 | `stunned`; `two_color_storm` |
| Lightning Strike | Spell Circle 0–280 | 30 / 150 | 2.1 | r 56 | `stunned`; `lightning_strike_large` |
| Feather Barrage | Projectile ×7, 60° fan | 22 / 120 | 1.1 | — | `bleeding`; `blue_lightning_arc` |
| Thunder Dive | Leap 90–240 | 28 / 150 | 2.2 | r 60 | `stunned`; `lightning_burst_large` |

`tempest_roc` has no Melee attack: at point-blank range only its circle spells fire (both start at range 0), which suits a flier that fights from the air.

**Drops** (`loot.json`, `boss: true`, so the economy boss gold/diamond multipliers apply): each kill guarantees region materials (`heartwood`, `swamp_toxin`, `storm_feather`) like the peers; the unique catalyst is a rare roll (weight 10 of 129 per roll, `max: 1`, 3 rolls, so roughly one kill in five).

| Item (id) | Rarity / price | Used by |
| :--- | :--- | :--- |
| `rootwarden_heart` (265) | epic, 400 | Forge catalyst of tier-5 items, +7..+10 (×1 per attempt, [enhancement.md](enhancement.md) §2); `abyssal_crown` recipe (×1) |
| `matriarch_gland` (266) | epic, 400 | Forge catalyst of tier-4 items, +7..+10 (×1 per attempt); `enchant_scroll_ancient` recipe (×1) |
| `tempest_plume` (267) | epic, 420 | Forge catalyst of tier-6 items, +7..+10 (×1 per attempt); `enchant_scroll_ancient` recipe (×1) |

Base prices are the highest of any monster material (`rough_gem` 150, `harpy_talon` 85) while keeping `ConfigIntegrityTests.Recipes_NeverDestroyBaseValue`: the legendary `abyssal_crown` (1800) keeps its six ingredients and adds one `rootwarden_heart` (inputs 1660). The Ancient Enchanting Scroll (2,500) takes one `matriarch_gland` and one `tempest_plume` on top of its ingredients (inputs 2,150); the Greater scroll has no value headroom (700 vs 679) and stays boss-free. Scroll base prices, and so the enchanting grind targets ([enchanting.md](enchanting.md) §3), are unchanged. Forge catalysts are per item tier since prompt #19 (ADR-024 D8): the three boss drops gate +7..+10 on tier 4–6 gear, and lower tiers use regular drops reachable at their level.

Gear from prompt #13 also consumes them ([economy.md § 9](economy.md#9-gear-tiers--the-long-grind)): `rootwarden_heart` in the `stormcaller_bow`, `matriarch_gland` in the `stormscale_mantle`, and `tempest_plume` in the `stormscale_circlet` and `tempest_cleaver` (one each).

**Animation & VFX.** Telegraphs come from `AttackTelegraphRenderer` and impact sprites from each attack's `visualVfxId` (existing `resources/vfx/` sheets; no new packs). Hurt recoil (`MonsterHurtPose`, 40% amplitude for bosses) and the death collapse (`MonsterDeathPose`) are the shared procedural poses. Below `BossEnrage.HealthFraction` (45% HP) a boss (any `isBoss` monster, including the existing three) is enraged: the server brain applies the boss's `enrage` block from `monsters.json` (`speedMultiplier`, `damageMultiplier`, each in [1, 2]; default ×1.15 speed and ×1.18 damage; the threshold stays shared because the client needs it), and the client paints `RigOverlay.EnrageAura` (crimson aura, flame tongues, rising embers) from replicated health, with no wire change. See `docs/screenshots/bosses_showcase.png` and `docs/screenshots/boss_attack_phases.png` (`--showcase`).

### Biome rosters (`spawning.json`)

**Bold** marks each biome's signature: its most common spawn, by day and by night. Weights are `day` or `day/night`.

| Biome | Before (#11) | After (#12) |
| :--- | :--- | :--- |
| `BeachSand` | slime 80, death_knight 26/36, skeleton 20/40 | **slime 80**, thornback_boar 25/15, skeleton 20/40 |
| `LushPlains` | slime 65/45, death_knight 28/38, skeleton 35/55 | **thornback_boar 75/60**, slime 65/45, skeleton 35/55 |
| `AncientForest` | slime 60/35, death_knight 28/38, skeleton 40/65 | **moss_warden 70/70**, slime 60/35, death_knight 28/38, skeleton 40/65, boar 30/20 |
| `BlossomWoods` | ash_wraith 100, slime 30, death_knight 15/24 | **bloom_moth 80/90**, moss_warden 45/45, slime 30 |
| `Savanna` | slime 65, death_knight 20/30, orc_shaman 35/55 | **thornback_boar 70/70**, slime 65, death_knight 20/30, orc_shaman 35/55 |
| `MistySwamp` | slime 65/40, death_knight 22/34, orc_shaman 35/60 | **bog_lurker 75/85**, slime 65/40, death_knight 22/34, orc_shaman 35/60 |
| `TropicalJungle` | slime 65, death_knight 20/30, orc_shaman 35/50 | **shade_panther 75/90**, slime 65, death_knight 20/30, orc_shaman 35/50, bloom_moth 30/20 |
| `DuneDesert` | rock_golem 50, skeleton 25, crimson_demon 25/45, slime 30, death_knight 15/25 | **dune_scorpion 60/55**, rock_golem 50, skeleton 25, crimson_demon 25/45, slime 30, death_knight 15/25 |
| `RedMesa` | rock_golem 50, skeleton 25, crimson_demon 25/45, slime 30, death_knight 15/25 | **dune_scorpion 45/30**, cinder_salamander 30/30, rock_golem 25, skeleton 25, crimson_demon 25/45, slime 30, death_knight 15/25 |
| `FrozenTundra` | frost_wolf 100, slime 30, death_knight 15/25 | **frost_wolf 100**, storm_harpy 40, slime 30, death_knight 15/25 |
| `AlpinePeaks` | frost_wolf 100, slime 30, death_knight 15/25 | **storm_harpy 110/110**, frost_wolf 80, slime 30, death_knight 15/25 |
| `VolcanicAshland` | crimson_demon 50/65, ash_wraith 50, slime 30, death_knight 15/25 | **cinder_salamander 60/70**, crimson_demon 50/65, ash_wraith 50, slime 30, death_knight 15/25 |
| `SkyAbyss` | — | *none* — the void around the Skyhaven TownHub safe zone; intentionally no monsters |

`RedMesa` is a shared desert/volcanic biome: its signature monsters (`dune_scorpion`, `cinder_salamander`) outweigh the older `rock_golem`.

`BeachSand` keeps `thornback_boar`: `shore_crab` is water-bound (`habitat` Shore–Medium, `preferredBiomes: ShallowWater`), so it cannot fill a land roster. BeachSand's three land monsters are `wild_slime`, `thornback_boar` and `skeleton_archer`.

`MonsterCatalogTests` guards the rosters: every land biome spawns ≥ 3 monsters, `SkyAbyss` has no monster (`MonsterCatalog_SkyAbyss_IsMonsterFree`), RedMesa's signature monsters outweigh the golem, every monster has a rig and loot table, and every material 231–246 drops from a monster table.

### Elite variants

`eliteVariant` on a monster must name another monster whose definition has `isElite: true` (e.g. `wild_slime` → `slime_king`, `orc_shaman` → `orc_warlord`). The biome signature monsters (`thornback_boar`, `moss_warden`, `bog_lurker`, `dune_scorpion`, `shade_panther`, `bloom_moth`, `cinder_salamander`, `storm_harpy`) have `eliteVariant: null` and rely on the night/day elite *rank* overlay (2% day, 12% night, `RigOverlay.EliteCrown`) instead of a separate elite archetype for now.

To add one later: define a new monster with `isElite: true` and its own archetype id, rig and loot table, then point the base monster's `eliteVariant` at it.

### Round 4 biome monsters

Nine regional monsters (archetypes 129–137) fill out mid-tier biomes and water zones (`spawning.json`, `loot.json`, `status_effects.json`).

| Monster | Arch | Biomes / Waters | Signature / Notable Drops | Status Procs |
| :--- | :-: | :--- | :--- | :--- |
| `tide_reaver` | 129 | `BeachSand` | `reaver_shell`, `leather`, `raw_meat` | `bleeding` |
| `sand_crawler_hatchling` | 130 | `BeachSand`, `DuneDesert` | `slime` table (`slime_gel`, `slime_core`) | `slowed` |
| `plains_stalker_hound` | 131 | `LushPlains`, `Savanna` | `hound_fang`, `beast_pelt`, `raw_meat` | `bleeding` |
| `gnoll_raider` | 132 | `Savanna` | `gnoll_hide`, `beast_pelt`, `raw_meat` | `bleeding` |
| `gnoll_trapper` | 133 | `Savanna` | `gnoll_hide`, `beast_pelt`, `raw_meat` | `slowed` |
| `dust_djinn` | 134 | `DuneDesert` | `djinn_ember`, `arcane_dust`, `ember_shard` | `blindness`, `burning` |
| `sand_wyrm` | 135 | `DuneDesert`, `RedMesa` | `wyrm_scale`, `chitin_plate`, `raw_meat` | `poisoned` |
| `tundra_yeti` | 136 | `FrozenTundra`, `AlpinePeaks` | `yeti_fur`, `beast_pelt`, `raw_meat` | `frostbite`, `stunned` |
| `reef_siren` | 137 | `ShallowWater`, `DeepOcean` (Medium/Deep) | `siren_scale`, `ectoplasm`, `slime_gel` | `weakness`, `slowed` |

### Round 4 phased bosses

All three use `landBossLairs` (the existing arena-clearing lair source, no worldgen change), the peer timers (activation 1280, respawn 54000, idle despawn 3600, grace 600) and a `boss: true` loot table with one epic trophy (two workbench recipes: a Greater Enchant Scroll or 3 Rough Gems).

| Boss | Arch | Lair biomes | Phases | Trophy |
| :--- | :-: | :--- | :--- | :--- |
| `sun_scarab_pharaoh` | 138 | DuneDesert, Savanna | above 70%: poison sand cone, 6-bolt scarab volley; 70% and below: summons 3 dune_scorpion, stunning burrow leap; 45% and below: Solar Flare (self-heal 3%) | `pharaoh_ankh` |
| `tidecaller_hydra` | 139 | BeachSand, LushPlains | water-jet cone, triple bite; 60% and below: summons 2 tide_reaver; 40% and below: Maelstrom | `hydra_fang` |
| `gnoll_warchief` | 140 | Savanna | leap, cleave; 75%-40%: war cry summons 2 gnoll_raider; 45% and below: ground slam; 40% and below: war cry summons 2 gnoll_trapper | `warchief_banner` |

## 3. Attack Timeline & Wire Contract (`EntityAttackPhase`, `0x1238`)

Every attack uses `Windup → Travel → Active → Recovery` (0-tick phases skipped). **Damage resolves only in `Active`.**

- **Melee**: locked direction windup → lunge → arc hit check every active tick (max 1 hit/target).
- **Projectile**: tracking aim windup → spawns projectile on first active tick (`ProjectileLaunchedEvent`).
- **Spell**: locked ground telegraph (`Circle`/`Cone`) → delayed detonation on first active tick.
- **Leap**: locked landing point (clamped `maxRange`) → airborne travel → landing AoE on first active tick.

`AttackPhaseChangedEvent` broadcasts on each phase start and on finish/interrupt (`Phase = None`). Client (`MonsterAttackAnimator`, `AttackTelegraphRenderer`) interpolates locally via `PhaseDurationTicks` and `phaseMarks` without per-tick packets ([ADR-013](adr/ADR-013-entity-attack-phase-packet.md)). Night (`RigOverlay.NightGlow`) and elite (`RigOverlay.EliteCrown`) visuals are painted on the rig, never as scene lights.

## 4. Difficulty Scaling & Spawning (`spawning.json`)

**Level curve** (smoothstep across `level.bands` from world origin / spawn):
- `heartland` (0–200 tiles): L1→8 · `frontier` (200–1000): L8→25 · `outer_wilds` (1000–2500): L25→50 · `endgame` (2500–5000): L50→80 · beyond: +1 per 2000 units (max 100).
- **Stat multiplier**: `min(cap, (1 + perLevel × (level - 1)) ^ exponent)` — HP (`0.14`, `1.15`, ×40), Damage (`0.10`, `1.05`, ×25; non-boss base damage was raised ×1.7 in round 4), Armor (`0.08`, `1.0`, ×10), Speed (`0.005`, `1.0`, ×1.3).
- **Night** (`19:00–05:00` server time): ×1.3 HP/damage/armor, ×1.5 cell density, 12% elite chance (vs 2% day), `nightWeight` tables. Applied on spawn.
- **Spawner rules**: 768-unit cells (cap 3 day / 5 night, ~4.5 / ~7.5 monsters per 1280×720 screen), `safeZoneRadius` 480 (15 tiles), `minSpawnDistanceFromAnchor` 384 (12 tiles), seeded with server epoch subkey ([ADR-026](adr/ADR-026-server-secret-gameplay-entropy.md)).
- **AI pressure (round 4)**: land monsters leash at 320–420 units (frost_wolf and shade_panther keep 460/480 because their flee run is longer), night aggro is at least ×1.3, ash_wraith and bog_lurker hunt in packs, and every biome signature monster has an Elite-only (`requiredRank` 2) stronger version of one of its attacks.
- **Ranks and champion affixes** (`spawning.json → ranks`, ADR-048): `tiers` holds the stat, XP, loot-roll and proc multipliers of each rank (Normal..Boss, in order); `eliteSpecies` / `normal` hold the rank roll chances (`base + distance × min(1, d / distanceScale) + night`, tested in order, then `fallback`). Champion rolls 1 and Mythic 2 distinct `affixes` (vampiric life steal, frenzied speed, stoneskin armor, venomous poison proc). Affixes are server-only: they live in `MonsterComponent.AffixMask` and are not sent to clients.
- **Validation**: `MonsterCatalog.FromJson` and `SpawningConfig.FromJson` fail fast on unknown fields, invalid bands, or biome/habitat mismatches (`tests/engine/Carbon.Creatures.Tests`).
