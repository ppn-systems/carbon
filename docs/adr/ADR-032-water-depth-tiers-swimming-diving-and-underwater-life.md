# ADR-032: Water Depth Tiers, Swimming, Diving and Underwater Life

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amended by**: [ADR-211](ADR-211-what-the-sea-took.md) (D11: breath comes back slowly on board above Deep and Abyss water)
- **Scope**: `engine/Carbon.Maps`, `engine/Carbon.Simulation`, `engine/Carbon.Survival`, `engine/Carbon.Creatures`, `contracts/Carbon.Contracts.Items`, `server/Carbon.Application`, `desktop/`, `resources/`

## Context

Previously, `WhittakerBiomeResolver` cut `DeepOcean` (< 0.22) and `ShallowWater` (< 0.32) from raw continental noise, `DeepOcean` was completely impassable, and narrow rivers with `flow >= 4` received solid navy-black stripes. The owner requested enterable deep water with step-by-step depth tiers, swimming, diving with oxygen, underwater darkening/visibility fog, water monsters, an abyss boss, and optimized map generation. Generation must remain a pure function of `WorldGenSettings` (never touching `GameplayEntropy`, ADR-026).

## Decision

### Generation (PR 1, `GeneratorVersion = 19`)
- **D1 — Continuous depth field**: Encoded in `MapTile.Elevation = SeaLevel - depth` (`WaterDepth.ToElevation` / `WaterDepth.Of`), preserving wire/chunk-delta compatibility. Tiers (`WaterDepthTier`): `Shore` (≥ 0.004, wade, `ShallowWater`), `Shallow` (≥ 0.015, wade, `ShallowWater`), `Medium` (≥ 0.045, swim, `ShallowWater`), `Deep` (≥ 0.10, dive, `DeepOcean`), `Abyss` (≥ 0.20, dive dark, `DeepOcean`).
- **D2 — Monotone sea shelf**: 16-tile routing-cell chamfer distance-to-land field (+16-cell seam cap) drives `SeaDepthAtCoastDistance(d)` (Shore ≤ 4, Shallow ≤ 14, Medium ≤ 40, Deep ≤ 120, Abyss > 120 up to 220).
- **D3–D5 — Rivers & drainage**: Half-width `(2.2 + 1.7·√flow) × flare` (max 18 tiles); parabolic channel depth `0.0055 × (width - 1)` capped at `0.16` (so streams < 8 tiles never exceed waist-deep, and inland water never hits Abyss), with natural wade fords every ~8 zones. Banks cap at 2.6-tile width; every river drains to sea, river, or pool (≥ 1.5× width, min radius 6).
- **D6, D7 — Tier-based readers & villages**: Landmarks, road bridges, and chunk bridges query `WaterDepthTier` instead of magic elevations. Village sites (radius ≥ 16) require ≥ 6/8 dry points on the 0.7× radius ring.
- **D8, D9 — Migration & performance**: `GeneratorVersion = 19` resets natural prop states and villages via `ChunkDelta.MigrateTo` while preserving player edits/structures. Cached chunks allocate 0 B; single-pass spline clipping keeps hydrology regions ~30 ms.

### Swimming, diving & oxygen (PR 2, server)
- **D10 — Movement & stamina**: `ChunkWorld2D.GetSwimStateAt` maps tier to `Walking`, `Wading`, `Swimming`, `Diving`. Speed scales bilinearly from synced `resources/config/water.json` multipliers. Players use `SwimmingColliders.AsSwimmer` (clears `TerrainMask.DeepWater`); land creatures remain blocked. Swimming/diving sets `NeedsActivity.Swimming` and drains `stamina.json` `swimDrainPerSecond` (5) via `StaminaMeter.TryDrain` (ADR-033 D8).
- **D11 — Server-authoritative oxygen (`OxygenService.Step`)**: Pool `oxygen.maxSeconds` (30 s); drains 1/s in Deep, 1.5/s in Abyss, refills 10/s elsewhere. At 0, applies ADR-029 `drowning` (Refresh, 8 dmg/s, lethal, `healthRegenMultiplier = 0`; removed once on surfacing) and kills via `DeathCause.Drowning` (3). Not persisted (always full on enter).

### Client underwater view (PR 3)
- **D13 — Visuals & HUD** (amended by prompt 155, issue 485; the caustics and bubbles on the screen by [ADR-143](ADR-143-water-is-drawn-in-the-world.md)): `WaterView` reads swim state/depth from client-predicted terrain and oxygen from `PlayerOxygenSync`. **Depth is light, not paint.** All of it is cosmetic and client-only:
  - `DepthLight` multiplies the scene's ambient light while diving, from (0.66, 0.90, 0.97) at the top of Deep water to (0.24, 0.42, 0.56) on the abyss floor, never below (0.11, 0.18, 0.27), at night too; `Atmosphere` applies it in one place and night vision keeps its floor.
  - `WaterBody` lays the water's own blue over the deep tiles only, under ripples, waterfalls and everything that stands in them: the deep floor's texture is nearly black and light alone cannot show it. It is lit like the rest of the scene, and night vision takes its night colours. Shallower water keeps its own colour.
  - `UnderwaterLook` only colours the water: a thin tint (alpha 24–60), a blue fog from the screen edge (day or night blue, clear radius 0.66 → 0.38 of the half diagonal), surface caustics to the end of Medium water, shafts of daylight above the abyss (not at night, not on Low) and square bubbles on the pixel grid.
  - The dark is lit by lights in the light map: `DiverLights` (the local diver, fading in over 400 ms, and up to eight others) and `CreatureLights`, which collects the optional `lights` of a monster's rig file (the form props use, plus `breathSeconds` and `windupScale`). `drift_jelly`, `abyss_eel` and `abyss_leviathan` carry them.
  - Also: centred oxygen bar above vitals, `swim`/`dive` clips in `base_hero.cvg.json`, and `[water]` localization keys.

### Water creatures & Abyss boss (PR 4)
- **D14 — Water creatures**: `shore_crab` (Shore–Medium), `piranha_slime` (Shallow–Deep), `drift_jelly` (Medium–Deep), `abyss_eel` (Deep–Abyss) configured in `monsters.json` (`habitat`), `spawning.json` (`waterSpawnTables[tier]`), `status_effects.json` procs, and `water`-tagged loot tables. Colliders clear `TerrainMask.LandWalker` and keep only habitat `TerrainMask.WaterBound` bits; AI paths on `ITileWalkabilityGrid.ForTerrainMask` and uses nav-grid LOS so deep-water AI sees targets. (The line of sight part is amended by [ADR-144](ADR-144-what-stops-a-body-and-what-hides-a-target.md).)
- **D15 — Abyss boss (`abyss_leviathan`, archetype 114, `isBoss`)**: `AbyssLairs` places deterministic lairs in 1024-tile cells (`spawning.json → bossLairs.lairChance = 0.35`) where Abyss extends ≥ 4 tiles in 8 directions. `BossLairSystem` activates within `activationRadius` (40 tiles), despawns after `idleDespawnTicks` (2 min) outside `combatGraceTicks` (20 s), and respawns after `respawnTicks` (30 min). Uses 3 telegraphed attacks (`Tidal Crush`, `Abyssal Lunge`, `Tail Sweep`), stuns at ≥ 15% max HP, applies `bleeding` level II, and drops `"boss": true` loot.

## Wire & Config

- **D12 — Opcode (`0x4080–0x4087` reserved)**: S2C `PlayerOxygenSync` (`0x4080`) sent to owner on enter, swim-state/tier change, or whole-percent oxygen change (swim state, depth tier, oxygen ms, max oxygen ms).
- **Config**: `resources/config/water.json` (synced, hot-reloadable); updates to `monsters.json`, `spawning.json`, `status_effects.json`, `stamina.json`.
