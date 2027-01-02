# ADR-041: World Light Map and a Single Post Pass

- **Date**: 2026-11-27
- **Status**: Accepted
- **Amends**: [ADR-005](ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md), [ADR-023](ADR-023-client-localization-and-vietnamese-font.md) (`[display] graphics_quality`)
- **Scope**: `graphics/Carbon.Graphics.OpenGL`, `graphics/Carbon.Graphics.Batching`, `desktop/Carbon.Desktop.Rendering`, `desktop/Carbon.Desktop`, `resources/localization`, `tests/desktop`

## Context

Previously, the world drew straight to the back buffer with a multiplicative ambient quad and additive 290-vertex circle lights on top, which washed out night colors instead of revealing art inside pools of light, while villages emitted no light. This ADR adds an offscreen light map and single composite shader pass scaled across GPU presets.

## Decision

- **D1, D2 — Offscreen targets & half-res light map**: `RenderTarget2D` provides RGBA8 color FBOs (no depth). On Medium/High, the world (including weather) renders to a full-res scene target while lights render additively at half value (doubled in composite for > 1× overbright) into a half-res light map cleared to hourly ambient. Each light uses two radial-gradient fans (`GeometryBatch.FillRadialGradient`, 42 vertices vs. 290). (amended by prompt 184) A light is one quad of a pre-baked falloff texture that holds both glows (a second texture without the bright middle for coreless lights), and where a point light falls the grade of the hour steps back 60 %. The composite passes the four flame colours of `FlamePalette` through ungraded, so a flame shows as drawn at every hour and in every weather.
- **D3, D4 — Single composite pass (`WorldPostPipeline`)**: Empty-VAO full-screen triangle computing `scene × light map`, High-only 12-tap light-map bloom (no bright-pass/downsample chain), hue-preserving luminance shoulder, time-of-day grading (desaturated ambient while preserving saturation in point-lit pools), vignette, and half-LSB dither. Nameplates and HUD remain ungraded.
- **D5, D6 — Presets (`GraphicsQuality` → `PostPassPlan`)**:
  - `Low`: no offscreen targets (legacy ambient multiply + gradient fans); default for software rasterizers (`llvmpipe`, `SwiftShader`).
  - `Medium`: light map + grading + vignette; default for integrated GPUs (Intel, Radeon APUs, mobile).
  - `High`: Medium + light-map bloom; default for discrete GPUs.
  - Configurable in Settings (the line `display.quality = auto|low|medium|high`) or overridden by `CARBON_GRAPHICS_QUALITY`.
- **D7, D8 — Village/firefly lights & scope**: `RoofRenderer.CollectLights` emits window, door-spill, stove/forge, and well-lantern lights; night fireflies emit small lights on Medium/High. Purely cosmetic and client-only (`graphics/`).

## Note (2026-12-26, prompt 329)

The menus ask `MenuStage.QualityInUse`, the answer of `GraphicsQualityPolicy.Resolve` over the forced value, the choice and the chip's name. Before, they looked at the saved choice alone, so a menu on auto was drawn as High on every machine.

## Note (2026-12-26, prompt 329): the line of the choice

The line is `display.quality`. The old `display.graphics_quality` is an unknown line: reported, dropped at the next save and kept in the `.bak`, with no conversion. A new player once started on High and saving any row wrote it, so the old line cannot say whether High was chosen. Whoever had chosen Low or Medium starts once on auto.

## Note (2027-01-02, prompt 488): headroom in the light map

- The map is cleared to black and holds the lamps alone. The composite adds the ambient, in the steps of 2/255 the old clear colour had, so a pixel no lamp reaches is the same.
- A full channel of the map stands for 3, not 2 (`LightMapRange`). The scale is in the colour of each quad, not its opacity, so that one lamp stays within 2/255 of what it was on grey paving.
- The light (ambient plus map) is limited by its strongest channel to 2, with its hue kept, for the bloom too. The limit begins at one full lamp over the ambient (1.4 above its strongest channel). Before, each channel clipped at 2 by itself and fires that overlap turned yellow, then greenish white.
- Where the hue comes back, red can rise on screen as green falls, because the shoulder works on luminance. Luminance does not rise.
- No new pass, draw call or float target.
