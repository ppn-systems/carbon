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
