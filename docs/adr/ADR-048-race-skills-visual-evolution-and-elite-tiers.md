# ADR-048: Race-Based Active Skills, 5-Slot HUD Bar, Visual Evolution, Raster VFX Pack, Monster Elite Tiers & Land Bosses

- **Date**: 2026-11-29
- **Status**: Accepted
- **Amends**:
  - [ADR-005](ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md) (authorizes curated pixel-art VFX spritesheets under `resources/vfx/`)
  - [ADR-008](ADR-008-standardized-nine-slice-ui-ranged-combat-and-station-forging.md) (extends raster asset carve-out to `resources/vfx/`)
  - [ADR-013](ADR-013-entity-attack-phase-packet.md) (`EntityAttackPhase` carries `VisualVfxId` and `AttackKind`/`Phase` for distinct boss & monster skill visuals)
  - [ADR-030](ADR-030-classless-empty-handed-start.md) (replaces dead `ClassAdvanced` skill gate with race-based skill access from `races.json` / ADR-042)
  - [ADR-036](ADR-036-status-effect-levels-and-monster-effect-abilities.md) (adds per-attack status procs and elite-tier rank scaling)
  - [ADR-039](ADR-039-no-save-compatibility-before-release.md) (bumps `CarbonProtocol.Version` to 9 and `CharacterProgressionBinaryCodec` to v2)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Combat`, `engine/Carbon.Creatures`, `server/`, `desktop/`, `resources/`, `tests/`

## Context

1. Player characters start classless (`HeroArchetypeClass.None`, ADR-030), which left the 3 hardcoded class-gated skills in `SkillCatalog` unreachable. The owner wants skills governed by **Race** (`races.json`, ADR-042), starting with **Human (`id = 1`)** able to learn all branches (melee, ranged, arcane/elemental magic, survival/buffs).
2. Active skills should live in a compact **5-slot clickable skill bar above the HP/MP/Stamina vitals cluster** — click-to-cast with cooldown dimming/countdown, player-customizable slot assignment (limit 5 active slots on screen), and optional user-defined keybinds in `settings.ini` instead of hardcoded keys (resolving the `Key.R` conflict).
3. Raising a skill's rank (`1..5`) should strengthen its mechanics *and* visually evolve its presentation (Tier 1: Lv 1–2, Tier 2: Lv 3–4, Tier 3: Lv 5).
4. Curated spritesheets from *Super Pixel Effects Gigapack (Free Version v3.3.0)* by **Will Tice / unTied Games** provide crisp 15 FPS animations that pair cleanly with `Carbon.Graphics.Animation` (`SpriteAtlas` + `SpriteBatch` + `ImageDecoder`) without replacing the `.cvg.json` vector rig system.
5. Monsters need combat variety without overwhelming early encounters: normal spawns randomly roll an **Elite Rank & Title** (`0..4`: Normal → Veteran → Elite → Champion → Mythic) where higher ranks unlock the species' special skills, stronger stats, scaled procs, distinct overhead badges/colors, and better rewards. Meanwhile, Abyss Leviathan (`abyss_leviathan`) plus **2 new Land Bosses** (`crimson_overlord`, `glacial_titan`) bring multi-phase boss encounters to land biomes.

## Decision

1. **D1 — Curated Raster VFX Atlas Library (`resources/vfx/`) & Attribution**:
   - Curated animations from *Super Pixel Effects Gigapack (Free Version v3.3.0)* (Will Tice / unTied Games) are repacked into compact 2D grid spritesheets (`<= 2048×2048`) under `resources/vfx/` with a manifest `resources/vfx/vfx.json` (parsed via Native AOT `System.Text.Json` source generation), credited in localization / docs / README (`Pixel Art Assets - Will Tice / unTied Games`).
   - `resources/art/` remains 100% vector (`.cvg.json`), enforced by `VectorArtCatalogTests`. `ResourceTests.s_rasterAllowedFolders` adds `"resources/vfx/"`, and `Carbon.Desktop.csproj` copies `resources/vfx/**/*` to output.
   - `WorldSceneRenderer.Render` renders active `SpriteVfxRenderer` instances via `SpriteBatch` (with `TextureFilter.Nearest`, `BlendState.Additive` / `NonPremultiplied`, 15 FPS playback) alongside procedural `ActionVfxRenderer` fallbacks (preserving headless tests where `spriteBatch == null`).

2. **D2 — Race-Gated Skills, Expanded Skill Catalog & Server Sync (`skills.json`)**:
   - `resources/config/skills.json` defines player skills (`AllowedRaceIds`, `MinLevel`, `EffectKind`, `ScalingMode`, `AnimArchetype`, costs, rank scaling, and `VisualTiers[3]`) and is synced from server to clients per ADR-014 (`SyncedSkillCatalog`), avoiding client-owned balance constants (`ServerAuthorityTests`).
   - Human (`raceId = 1`) accesses all 9 shipped skills across Melee, Ranged, Arcane/Elemental, and Survival branches once `Level >= MinLevel`.
   - `PlayerActionService.UseSkill` supports `ArcStrike`, `SelfRestore`, `ProjectileVolley` (multi-arrow / elemental bolts), `DashStrike` (directional dash + cleave + buff/debuff), `DelayedZone` (ground AoE with windup VFX + status proc), and `SelfBuff` (speed/defense/regen aura).

3. **D3 — 5-Slot Active Skill Bar, Progression Persistence & Smart Click Aim**:
   - `CharacterProgressionState` tracks up to `5` equipped active skill slots (`EquippedSkillSlots`), persisted in `CharacterProgressionBinaryCodec` (`FormatVersion = 2`) and synced in `PlayerStatsSync` (`[SerializeOrder(29)] ushort[] EquippedSkillIds`). New C2S packet `EntityEquipSkill` (`EntityOpCode.EquipSkill = 0x1206`) assigns or clears slots `0..4`.
   - `SkillBarWidget` renders horizontally centered **above `VitalsClusterWidget`** (pushing `OxygenBarWidget` cleanly above the skill bar and hiding during `BuildPalette` docking). Clicking a slot casts immediately; directional skills clicked via the bottom HUD bar automatically aim toward the locked target (or facing direction) instead of aiming down at the HUD button.
   - `DesktopInputController` drops hardcoded `Q`/`R`/`V` skill binds; `[keybinds]` in `UiSettings` (`settings.ini`) lets players optionally bind keys to skill slots `1..5`.

4. **D4 — Skill Rank Visual Evolution (`SkillCastBroadcast`)**:
   - `SkillCastBroadcast` appends `[SerializeOrder(4)] byte SkillRank` so both local players and remote observers render Tier 1 (`1–2`), Tier 2 (`3–4`), or Tier 3 (`5`) VFX, scaling, additive bursts, and lights. `CarbonProtocol.Version` increments to `9`.

5. **D5 — Random Monster Elite Ranks ("Tinh anh phân danh hiệu") & Per-Attack Skills**:
   - `MonsterRank` (`0 = Normal`, `1 = Veteran`, `2 = Elite`, `3 = Champion`, `4 = Mythic`) is stored in `MonsterComponent.Rank` and replicated in `EntitySpawn` (`[SerializeOrder(25)] byte MonsterRank`).
   - Normal spawns roll `MonsterRank` deterministically in `MonsterSpawnerSystem` (chances grow modestly with distance and night):
     - Rank `0` (**Thường**): baseline stats (`1.0x`), executes only basic/primary attacks (`RequiredRank == 0`) — keeps early exploration fair.
     - Rank `1` (**Chiến Binh / Veteran**): `1.35x HP`, `1.15x DMG`, `1.05x Armor`, unlocks Rank-1 monster skills, emerald/cyan nameplate pip + title prefix.
     - Rank `2` (**Tinh Anh / Elite**): `1.85x HP`, `1.32x DMG`, `1.06x Spd`, unlocks special AoE/spell skills + bonus XP (`1.8x`), violet nameplate + diamond badge.
     - Rank `3` (**Bá Chủ / Champion**): `2.65x HP`, `1.55x DMG`, `1.10x Spd`, `+1` status effect level + `2.8x` XP/loot rolls, amber/orange glow & double badge.
     - Rank `4` (**Huyền Thoại / Mythic**): `3.80x HP`, `1.85x DMG`, `1.15x Spd`, `+2` status effect level, full skill kit + crimson/gold aura (`4.5x` XP & guaranteed bonus drop).
   - Named elite/boss species (`slime_king`, `orc_warlord`, bosses) always enforce at least Rank 2 (`isElite`) or Boss Rank 5 (`isBoss`).

6. **D6 — Two New Land Bosses & Multi-Phase Boss AI (`MonsterBrainSystem` + `AttackSystem`)**:
   - `AttackProfile` & `AttackProfileDefinition` add `RequiredRank`, `MinHpFraction`, `MaxHpFraction`, `ProjectileCount`, `SpreadDegrees`, `VisualVfxId`, `CastVfxId`, `SelfHealFraction`, `SummonMonsterId`, `SummonCount`, and `OnHitEffect` (`key`, `chance`, `level`).
   - `AttackHitList` expands capacity from `4` to `16` (`AttackHitList` backed inline or span-based inside `AttackSystem` / expanded component) so boss AoEs hit full groups cleanly.
   - `EntityAttackPhase` appends `[SerializeOrder(12)] byte VisualVfxId` so clients draw attack-specific Gigapack telegraphs and bursts.
   - `BossLairSystem` generalizes from a single abyss boss to biome-matched **lair entries** (`spawning.json → bossLairs[]`):
     1. **`abyss_leviathan`** (`Abyss` lairs) — upgraded with Phase 2 Lightning Tempest + `abyss_eel` summon.
     2. **`crimson_overlord`** (*Hỏa Ngục Ma Vương*, `VolcanicAshland` / `RedMesa` land lairs, `archetypeId: 115`) — Hellfire Meteor Storm, Infernal Dash Cleave, Flame Nova (`burning II`), Phase 2/3 Enrage.
     3. **`glacial_titan`** (*Băng Sơn Cự Thần*, `FrozenTundra` / `AlpinePeaks` land lairs, `archetypeId: 116`) — Permafrost Earthshatter, Glacial Lance Barrage (3→5 ice lances), Absolute Zero Nova (`frostbite` + `slowed`), Phase 2 Frost Aegis.
