# Carbon `.cvg.json` Art Bible & Studio Guide

All visual rules in `Carbon.ArtStudio` derive directly from `docs/art/look.md`, `desktop/Carbon.Desktop.VectorArt`, and `tests/desktop/Carbon.Desktop.Tests`.

## 1. Core Rendering Rules

- **ADR-051 Pixel-Art Grid:** World entities, mounts, boats, props, structures, biomes, and camp assets render to a low-resolution target with `GeometryBatch.MinLineThickness = 1.5` and integer `Nearest` upscaling. Only HUD item slots (`44×44` bag, `54×54` hotbar) and `16–36 px` UI badges render at native widget pixel scale.
- **Convex Polygons Only:** `GeometryBatch.FillConvexPolygon` requires convex polygons. Run `fix` to automatically triangulate concave polygons and remove duplicate consecutive vertices.
- **Upper-Left Lighting & Default Cel-Shading (`shade: 1.0`):** Keep key highlights upper-left and shadows lower-right so `ShadeRamp` cel bands (`LightBand` / `DarkBand`) align with the world light direction. Omit `"shade"` (default `1.0`) on primary volumes so the engine paints 3-band cel shading automatically; use `"shade": 0` only on small flat specular dots, decals, or multi-band plank strips.
- **Cohesive Storybook Palettes:** Use unified `$palette` dictionaries per asset with slightly muted, warm/cool-shifted hues matching `resources/art/`. Avoid clashing neon fills; biome `cliffStrata` should use natural dark rock strata rather than bright neon stripes.

## 2. Category Schemas & Conventions

- **Items (`items/*.cvg.json`):** Span `[-10..10]` design units. Use `0.75 u` inset 3-value planar bevels (dark-outlined base polygon framing inset highlight and shadow polygons) + `0.65 u` `#FFFFFF` edge highlights. Must stay below `95%` `44×44` silhouette IoU against all shipped items. Armor sets `armorVisual` (`style`, `primaryColor`, `secondaryColor`, `trimColor`, `capeColor`).
- **Monsters (`monsters/*.cvg.json`):** Must define `arrival` (`rise`, `leap`, `gather`, or `burn`) and `impactMaterial` (`flesh`, `wood`, `stone`, `bone`, `slime`, `spectral`, `ember`, `chitin`). Provide `south`, `side`, and `north` shapes, `idle`/`walk`/`attack` (`phaseMarks.windupEnd/travelEnd/activeEnd`) clips using `tracks` + `t`, and optional `phasePalettes` (`phase2`, `rage`).
- **Villager NPCs (`npcs/*.cvg.json`):** `designHeight: 34`, `worldHeight: 46` (or `35`), `look` block (`skin`, `skinShadow`, `hair`, `hairHighlight`, `iris`, `hairPart`, `eyeStyle`, `hairLine`), and `8–34` shapes.
- **Mounts & Boats (`mounts/` & `boats/`):** Split into `<id>.cvg.json` (behind rider) and `<id>_front.cvg.json` (in front of rider). Both rigs must share identical `bonePivots`, and `_front` must set `animationsFrom: "<id>.cvg.json"`. Mounts place the rider's hips at `Seat` (`RiderSeat.HipHeight = 11`); boats place the rider's feet at `Seat`.
- **Props (`props/*.cvg.json`):** `schemaVersion: 2`, `paletteVariants`, `groundShapes` (foot near `y = 16`, shadow ellipse at index 0), `canopyShapes`/`canopyVariants` (un-outlined pixel foliage), and `remnantShapes` (wood-ring stump + chips). Woody bark uses `$barkDark` colored outlines instead of `#0F172A`.
- **Structures (`structures/*.cvg.json`):** Authored in `[0..32 × footprintWidth] × [0..32 × footprintHeight]` tile coordinates with `rotDeg` for rotated shapes.
- **Biomes (`biomes/*.cvg.json`):** `detailVariants` entries are `{ "shapes": [ ... ] }` objects in `[0..32]` tile coordinates.
- **Camp (`camp/*.cvg.json`):** Loaded via `uiIcons` with `categoryLabel: "Camp"` and ground baseline at `y = 0` (artwork extending upward in negative `Y`).

## 3. `SketchCompiler` High-Level Primitives (`*.sketch.json` -> `*.cvg.json`)

Use `build <sketch.json|dir> [outDir]` to compile `*.sketch.json` files containing these authoring primitives into standard convex `.cvg.json`:

- **`bevelPolygon`**: `points`, `color`, `highlightColor`, `shadowColor`, optional `rimColor`, `inset` (default `0.75`). Generates base outlined polygon + inset upper-left highlight and lower-right shadow facets.
- **`taperedCurve`**: `anchors`, `widths`, `segments`, `color`, optional `highlightColor`, `outlineColor`. Generates a smooth Catmull-Rom quad strip with outer perimeter outlines only (no internal cross-seams).
- **`loftedPatch`**: `topAnchors`, `bottomAnchors`, `cols`, `rows`, `rowColors`, optional `seamColor`, `outlineColor`. Generates curved clinker hulls, billowing sails, and awnings.
- **`foliageCrown`**: `lobes` (`{x, y, rx, ry}`), `edgeColor`, `darkColor`, `midColor`, `lightColor`, `tipColor`, optional `vines`. Generates 35–65 layered un-outlined organic leaf puffs.
- **`eyeCluster`**: `x`, `y`, `rx`, `ry`, `socketColor`, `irisDark`, `irisBright`, `pupilColor`. Generates multi-ring monster eyes with upper-left `#FFFFFF` catchlight.
