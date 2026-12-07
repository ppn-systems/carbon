# ADR-062: Worldgen Climate Regions, Ecotones, Clustered Props and Spaced Landmarks

- **Date**: 2026-12-06
- **Status**: Accepted
- **Follows**: ADR-002 (worldgen v12), ADR-039 (no save compatibility before release)
- **Scope**: `engine/Carbon.Maps` (`ClimateStage`, `WhittakerBiomeResolver`, `BiomeStage`, `BiomePropTables`,
  `PointOfInterestResolver`, `LandmarkRules`), `desktop/Carbon.Desktop.Rendering` (`ExploredMapArchive`),
  `tools/worldgen-preview`

## Context

The round-4 map research (`tools/worldgen-preview`, seeds 1337, 2 and 42 over 12,288 × 12,288 tiles) found these
problems:

- **Latitude stripes.** Temperature was mostly one sine of Y, so the overworld was horizontal climate bands repeating
  every ~4,800 tiles.
- **Cold lands dominated.** Frozen tundra was the largest biome at ~18 %, alpine peaks covered ~8 %, volcanic ashland
  0 % and swamps ~0.6 %.
- **Hard borders.** Biome borders were smooth, hard threshold lines.
- **Empty biomes.** Desert, mesa, beach and tundra had almost no props.
- **Few, unevenly spaced landmarks.** Only ~11 % of the 320-tile landmark sites held a point of interest, in clumps
  with large holes between them. Swamp villages almost never appeared.

## Decision

Each step bumps `ProceduralWorldGenerator.GeneratorVersion` and re-pins the golden hashes.

- **D1 — Climate regions (v31).**
  - The latitude band is kept but weakened: amplitude 0.16 and a ~14,000-tile wavelength.
  - It sits under a large warped regional temperature field.
  - Continental interiors dry out.
  - The adiabatic cooling starts higher (0.56) and is gentler (0.55).
  - `WhittakerBiomeResolver` thresholds are rebalanced so that every land biome covers at least 0.5 % of the map.
  - `BiomeDistributionTests` guards the shares: no land biome above 22 %, cold lands at most 24 %, deserts at least 1.5 %.
- **D2 — Ecotones (v32).** `BiomeStage` resolves the biome from temperature and moisture jittered by a fine noise
  (~50-tile features, a few hundredths). Borders interleave instead of following smooth iso-lines. The tile keeps the
  unjittered climate values.
- **D3 — Clustered props in sparse biomes (v33).** `BiomePropTables` adds two kinds of layer to desert, mesa, beach,
  tundra, alpine and ash lands:
  - a cluster layer, driven by the foliage noise, with outcrops, groves and stones;
  - a light base scatter, so no biome is bare.

  This is data only, using existing prop types.
- **D4 — Spaced landmarks (v34).**
  - **More sites settle.** 150/256 sites look for a settlement, up from 96/256.
  - **Spacing.** A site's best candidate gives way to a candidate in any of its eight neighbours that is both of higher
    priority (a fixed per-site hash; the starter site always wins) and closer than
    `PointOfInterestResolver.MinSpacing` = 200 tiles. Candidates are cached per site, so the result stays order
    independent and deterministic per seed.
  - **Village rules.** Swamp villages also accept tropical jungle. Desert villages settle up to 40 tiles from water
    instead of 22.
  - **Biome agreement (v35).** At least 42 of the 49 flatness samples around a candidate must share its biome, so
    a village's style matches the land around it and is not planned on a small ecotone island (D2).
  - **Result.** About 300 points of interest instead of ~180 in the survey window, with every village style present.
  - **Extension point unchanged.** New landmark kinds, such as boss arenas, still go through `LandmarkRules` and
    `LandmarkPlanners`.
- **D5 — Explored maps follow the generator.** The client's explored-map archive file name carries the generator
  version (`<world>_<seed>_g<version>_<character>.cmap`). A map explored in an older world is never drawn over the
  new one. Pins of the old file are left behind with it.

### Persisted chunk deltas across the version bump

Server chunk deltas are migrated on load by `ChunkDelta.MigrateTo`, unchanged by this ADR:

- **Kept:**
  - tile edits;
  - player-owned structures and their records;
  - construction sites;
  - no-roof marks;
  - furnaces on kept structures.
- **Dropped:**
  - natural prop states (chopped trees, mined ores);
  - planted trees;
  - faction-owned structures (generated villages, rebuilt from the new layout).

Consequences of this rule:

- **Tile edits carry the old terrain.** A tile edit stores a whole `MapTile`, so an edited tile keeps the biome and
  height it had in the old world.
- **Player builds keep their tiles.** Player builds stay on their tiles even where the new terrain under them has
  changed biome or height, or turned to water. With ADR-039 (no save compatibility before release), this is accepted;
  a fresh database avoids it.
- **Villages may land on player builds.** Villages move with the new generator, and a new village can be planned over
  a player's structures.

## Alternatives Considered

- **Continental mask in `ElevationStage`.** Rejected for now. It was tried at blends of 0.35-0.62 of a 0.10-0.25×
  frequency warped mask, with ridge belts.
  - At strong settings it made continents, but rivers merged into connected water bodies of more than 400,000 tiles.
    This broke the drainage invariant (`WaterDepthGenerationTests`).
  - The same settings cut villages by ~45 % and changed ocean share unpredictably.
  - At mild settings it changed little but still broke 11 seed-pinned tests.
  - Revisiting it needs hydrology changes first: `RiverNetwork` coast search and lake outflow.
- **Hydraulic erosion.** Rejected. It needs neighbourhood passes over whole regions, which per-tile sampling does not
  allow without a second region cache, and the three height levels would barely show it.
