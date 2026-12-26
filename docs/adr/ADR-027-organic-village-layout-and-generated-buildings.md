# ADR-027: Organic Village Layout Along Streets and Generated Building Footprints

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md) D2, D3, D9
- **Scope**: `engine/Carbon.Maps`, `resources/config/village_buildings.json`, `desktop/Carbon.Desktop.Rendering`

## Context

ADR-025's six fixed templates and ring placement produced repetitive boxes facing the well (mean door-to-well alignment 0.83–0.84) cramped into 16-tile sites with dirt streets and opaque roofs. Because villages are deterministic world-gen data shared between server materialization and client `LandmarkLayout`, generation must stay a pure function of the site hash (never `GameplayEntropy`). Revisions 2 and 3 reworked villages into organic, tile-built settlements built solely from player-buildable pieces.

## Decision

- **D1 — Generated footprints (`VillageBuildingGenerator`)**: Generates rectangular (houses 5–8×5–7, shops 6–8×6–7) or L-shaped footprints with 1–3 rooms separated by interior walls and doors (≥ 2 floor tiles per side, south exterior door), furnished by role (`Home`, `Smithy`, `Store`, `Storehouse`, open `Stall`) with guaranteed reachability to all floor tiles and NPC spots.
- **D2 — Plots carry templates**: `VillagePlot.Template` replaces `TemplateIndex`. `village_buildings.json` (format version 2) retains only style palettes.
- **D3, D7, D8 — Street layout & site size**: `VillagePlanner` lays a main street through the square using the layout hash's heading (plus 3–4 lanes, 2–3 tile building spacing). Villages are excluded from `RoadNetwork.IsConnected` (no inter-village roads). Site radius increased 16 → 26 tiles, placed 8–18 tiles from water, attempting 6–10 homes.
- **D4 — Placement**: Places smithy, store, storehouse, stall, and houses along street frontage (or within 8 tiles facing nearest street) on dry, level ground with a 1-tile margin; no duplicate footprints per village; retries up to 4 street layouts if < 2 houses fit.
- **D5 — Road raster**: `RoadNetwork.Rasterize` batches road/bridge tile checks per site rectangle (`PointOfInterestResolver.Roads`).
- **D9 — Building roles & materials**: Added `VillageBuildingRole.Storehouse = 4` and cells `y` (open-air paving) and `P` (roof pillar). Smithy and storehouse use stone floors/walls; homes/store use style wood/stone.
- **D10 — Kitchen gardens**: `LandmarkField` gardens placed beside home sides/backs on dry ground off streets/doors.
- **D11 — Player-buildable only**: Every generated structure has a placeable kit in `structures.json` (enforced by `VillageStructureKitTests`).
- **D13 — Pruned streets**: `VillagePlanner.PruneStreets` drops unjoined street/lane stubs and trims streets 1 tile past their last junction.
- **D14 — Paved streets & squares**: Square (radius 3.3), main street (width ≤ 1 tile), lanes/door paths (width ≤ 0.72), front steps, and diagonal corners are materialized as village-owned `VillageBlueprint.PavingType` structures (stone floor, or plank deck in swamp).
- **D15 — Cutaway roofs (amends ADR-025 D9)**: Touching rooms form one building; entering any room cuts away the entire building's roof. Other roofs fade by distance (`RoofRenderer.FadeFor` / `RoofAlphaAt`: 0.3 at walls to 1.0 at 3.5 tiles). Client-only.
  - *Note, 2026-12-25*: the fade by distance is gone. A roof is whole from the street, 35 % while its drawn area covers the body of a hero who stands outside it, and gone for the building he stands in; it takes 180 ms to get there (`RoofOpacity`, `RoofFade`). The light of a room passes its roof only as far as the roof is open.
- **D6, D12, D16 — Generator versions**: `ProceduralWorldGenerator.GeneratorVersion` bumped 17 → 18 → 20 → 21; golden fingerprints updated; existing worlds rebuild villages via ADR-025 D7 migration.

## Wire & Config

- `resources/config/village_buildings.json`: format version 2 (style palettes only).
- `LandmarkLayout` gains `Paths` and `PavedTiles`. Wire protocol unchanged; older generator versions are rejected at connect.
