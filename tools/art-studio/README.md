# Carbon.ArtStudio

Engine-true `.cvg.json` compiler, auditor, geometry normalizer, and OpenGL proof-sheet renderer for Carbon.

`Carbon.ArtStudio` compiles candidate blueprints directly through `VectorArtLibrary.LoadFromDirectory` (ADR-069 overlay pipeline) and renders Proof Sheets using Carbon's real OpenGL `GeometryBatch`, `VectorRigRenderer`, `GameFontSet`, and ADR-051 nearest-neighbor `RenderTarget2D` pixel-art targets (`MinLineThickness = 1.5`).

## Commands

Run from the repository root:

```bash
# Expand high-level *.sketch.json (curves, bevels, patches, foliage) into convex *.cvg.json
dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- build <sketch.json|dir> [outDir]

# Inspect any asset or shipped blueprint ID (e.g. items/starfall_greatsword, props/oak_tree)
dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- inspect <file|dir|id>

# Normalize coordinates, remove duplicate vertices, and triangulate concave polygons
dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- fix <file|dir>

# Compile through VectorArtLibrary and run category quality audits
dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- check <file|dir>

# Render 1280x720 4-panel PNG Proof Sheets (including 44x44 IoU silhouette check on items)
dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- proof <file|dir> [outDir]
```

## Architecture

- `Catalog/` — Asset classification (`AssetClassifier`) and ADR-069 temporary overlay compilation (`OverlayWorkspace`).
- `Authoring/` — High-level spline/bevel/foliage sketch compiler (`SketchCompiler`, `SketchPrimitives`, `SplineMath`), geometry normalizer & ear-clipping triangulator (`GeometryNormalizer`), plus blueprint inspector (`AssetInspector`).
- `Validation/` — Category quality gate (`QualityAuditor`) enforcing `VillagerArtTests`, `ItemArtShapeTests`, and `docs/art/look.md` rules.
- `Rendering/` — ADR-051 offscreen pixel-art surface (`PixelPanelSurface`), cel-banded shape painter (`CompiledShapeDrawer`), mount/boat kinematics (`RidePreviewPainter`), 44×44 OpenGL IoU scorer (`SilhouetteIoUScorer`), and 4-panel sheet composer (`ProofSheetComposer`).
