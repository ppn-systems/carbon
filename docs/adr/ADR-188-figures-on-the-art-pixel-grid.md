# ADR-188: Figures and Icons of the Interface Are Drawn on the Art-Pixel Grid

- **Date**: 2026-12-26
- **Status**: Accepted
- **Extends**: [ADR-051](ADR-051-pixel-art-render-mode.md) (pixel art now covers the interface's figures and icons, not only the world)
- **Scope**: `graphics/Carbon.Graphics.Batching/ArtPixels/`, `graphics/Carbon.Graphics.Batching/Geometry/GeometryBatch.cs`, `desktop/Carbon.Desktop.VectorArt/Interface/`, `desktop/Carbon.Desktop.Ui/`, `desktop/Carbon.Desktop.Hud/`

## Context

The world reads as pixel art (ADR-051), but the portraits, creatures and item icons in the interface are drawn with
smooth vector edges at the window's resolution. Beside the world they look like a different game. Text, panels, gauges
and lines are read, not looked at, and must stay sharp.

## Decision

- **D1 — One type draws figures and icons.** `InterfaceArt` (vector art) is the only way interface code draws a rig, an
  item or a shape list. It opens an art-pixel scope on the geometry batch and snaps the anchor to the grid. A guard test
  fails when interface code draws one of these another way.
- **D2 — A low-resolution pass inside the batch.** While a scope is open, `GeometryBatch` gathers its triangles in a
  second buffer. At the flush they are drawn into a transparent render target of `window / cell` pixels and laid back
  over the window with nearest sampling and premultiplied alpha. It costs at most two more draw calls a flush and no
  managed allocations. Inside a scope a figure is drawn
  with the full shapes and the overlays of the pixel look, as in the world, and that is part of the measured cost.
- **D3 — Laid over the sharp shapes.** The art layer is composited after the batch's own shapes. An overlay that must
  stay above a figure (a sweep, a chevron, a mark, a wash) is drawn inside the same scope, so it is pixelated with it.
- **D4 — Outlines stay closed.** Inside a scope, the minimum line thickness is one art pixel (ADR-051 D6), so an outline
  is never thinner than a cell.
- **D5 — Size of an art pixel.** It is one whole number of screen pixels for a whole window: one step finer than the
  world's, no coarser than `floor(UI scale × 1.5)` so an icon of eighteen units keeps at least nine cells across, and
  never below 2.

  | Window | UI scale (Auto) | World scale (Auto) | Interface art pixel |
  |---|---|---|---|
  | 1280×720 | 1 | 2 | 2 |
  | 1920×1080 | 1.5 | 3 | 2 |
  | 2560×1440 | 2 | 4 | 3 |
  | 2560×1440, chosen 1 | 1 | 4 | 2 |
  | 3840×2160 | 2 | 6 | 3 |

  A saved pixel scale replaces the world's Auto in the same rule.
- **D6 — Off means unchanged.** With Pixel Art off, or on the Low preset, the art pixel is 0 and everything draws as
  before.

## Consequences

- A screen that draws a figure sets `GeometryBatch.ArtPixelSize` for the frame; a batch that never does draws as before.
- The target is created on first use and recreated only when the window or the cell changes.
- Figures move on the art grid while they breathe or walk in place; they do not swim between cells.
- Sharp geometry drawn after a figure in the same flush lies under it unless it is inside the scope.

## Alternatives rejected

- **A cached atlas of rendered figures.** Figures animate, wear equipment and take a look, so the cache would be large
  and invalidated often, and filling it in a frame allocates.
- **Rasterising on the CPU.** It costs frame time on every animated figure and needs a second renderer.
- **Snapping vertices only.** Edges stay at window resolution, so nothing looks made of squares.
