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
| PostUpdate | `BossLairSystem` | Spawns/despawns `bossLairs` (e.g. `abyss_leviathan`) in open abyss cells (ADR-032 D15). |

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
- **Stat multiplier**: `min(cap, (1 + perLevel × (level - 1)) ^ exponent)` — HP (`0.14`, `1.15`, ×40), Damage (`0.10`, `1.10`, ×25), Armor (`0.08`, `1.0`, ×10), Speed (`0.005`, `1.0`, ×1.3).
- **Night** (`19:00–05:00` server time): ×1.3 HP/damage/armor, ×1.5 cell density, 12% elite chance (vs 2% day), `nightWeight` tables. Applied on spawn.
- **Spawner rules**: 768-unit cells (cap 2 day / 3 night, ~3 / ~5 monsters per 1280×720 screen), `safeZoneRadius` 480 (15 tiles), `minSpawnDistanceFromAnchor` 384 (12 tiles), seeded with server epoch subkey ([ADR-026](adr/ADR-026-server-secret-gameplay-entropy.md)).
- **Validation**: `MonsterCatalog.FromJson` and `SpawningConfig.FromJson` fail fast on unknown fields, invalid bands, or biome/habitat mismatches (`tests/engine/Carbon.Creatures.Tests`).
