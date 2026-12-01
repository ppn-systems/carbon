# ADR-051: Pixel-Art Render Mode (Low-Resolution World Target, Nearest Upscale, Camera Snap)

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amends**: [ADR-041](ADR-041-world-light-map-and-single-post-pass.md) (composite pass now reads a low-resolution scene target when pixel art is on)
- **Scope**: `desktop/Carbon.Desktop.Rendering/PostProcessing/`, `desktop/Carbon.Desktop.Rendering/Camera/`, `desktop/Carbon.Desktop.Rendering/Hud/` (settings), `graphics/Carbon.Graphics.OpenGL/Textures/RenderTarget2D.cs`, `graphics/Carbon.Graphics.Batching/Geometry/GeometryBatch.cs`, `tests/desktop/`

## Context

The owner wants Carbon to read as polished pixel art. The world already renders into an offscreen full-resolution
scene target, and one composite pass writes it to the back buffer (ADR-041). All art is declarative vector (see
`resources/art/README.md`: 0% raster), so there are no sprite sheets to swap in.

Rendering the same vectors into a low-resolution target and upscaling it with nearest-neighbour filtering gives a
pixel look without leaving the vector pipeline and without adding PNG assets.

## Decision

- **D1 — Pixel scale.** A `PixelArtMode` setting (on by default) renders the world at an integer down-scale of the
  window. `PixelArtPolicy.AutoScale(windowHeight) = max(2, round(windowHeight / 360))`, so 720p gives 2, 1080p gives 3,
  and 2160p gives 6. A saved `pixel_scale` of `2`, `3` or `4` overrides Auto.
- **D2 — Low-resolution scene and light map.** `WorldPostPipeline` allocates the scene target at
  `viewport / pixelScale`, and the light map at `LightMapSize` of that low-resolution size. Both are sampled with
  `TextureFilter.Nearest` when the scale is above 1. The composite pass dithers per low-resolution cell, so grain
  matches the pixels. Vignette and bloom already work in UV or light-texel space, so they scale without change.
  Targets are recreated only when the viewport, scale or filter changes. Frames allocate nothing.
- **D3 — Camera snap.** When pixel mode is on, the world view centre (camera position plus screen shake) is snapped to
  a low-resolution pixel boundary: `snapped = round(centre × zoom / scale) × scale / zoom`. Only the view matrix
  changes, so shake also moves in whole low-resolution pixels. Simulation positions are never rounded.
- **D6 — Minimum stroke width.** `GeometryBatch.MinLineThickness` (graphics, instance state) is set each frame on the
  world batch to one low-resolution pixel in world units (`scale / zoom`) in pixel mode, and to zero otherwise.
  `DrawLine` widens thinner strokes to it, and rectangles and circles are built from lines, so rig strokes, roof,
  construction and wading outlines all keep at least one low-res pixel. No static state is used.
- **D4 — Off means unchanged.** With `PixelArtMode = false`, or with the Low preset (which has no offscreen target), the
  scale is 1. The targets, filters, dither and camera are then exactly the ADR-041 behaviour.
- **D5 — Settings (amended 2026-12-01).** The toggle and scale option are restored per owner request (reverting the
  earlier removal). `settings.ini` gains `[display] pixel_art = true|false` and `pixel_scale = auto|2|3|4`. The Options
  page gets a Pixel Art toggle tile and a Pixel Scale tile that cycles Auto, 2, 3, 4.

## Consequences

- Strokes drawn through `GeometryBatch` are clamped to one low-resolution pixel (D6). Baked terrain and prop meshes
  (`VectorMeshBaker`) are not covered: they are written to vertex buffers at bake time, so they are a follow-up.
- Light-map lookups and the light scale are coarser: each light texel covers `2 × scale` screen pixels.
- Screenshots and captures are taken from the composited back buffer, so they show the pixel look automatically.
- The Low preset has no offscreen target, so pixel art has no effect there. That is intentional: Low exists for
  software rasterisers that cannot afford the extra pass.
- Camera snap works in screen space and assumes no camera rotation, which is the current default (rotation is 0).
- A viewport that is not divisible by the scale (for example 1366×768 at scale 2) gives a scene target that is
  `floor(size / scale)`, so the upscale is slightly uneven across the screen. Letterboxing is a follow-up.

## Alternatives rejected

- **Hand-drawn PNG pixel sprites.** This violates the 0% raster art rule and would need a new ADR plus an asset
  pipeline (sprite sheets, atlas packing, a second art source to keep in sync with the vectors).
- **Shader-only posterise or pixelate on the full-resolution frame.** This blurs edges and still shimmers when the
  camera moves, because sub-pixel positions are never snapped.
- **Rounding entity positions in simulation.** This changes gameplay positions and the wire format. Only the view
  matrix is snapped.
