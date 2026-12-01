# Prompt #11 — Pixel-art render mode (low-res world target + nearest upscale) with ADR

## Findings & Evidence
- Owner request: the game should look like polished pixel art.
- Verified: the world already renders into an offscreen full-resolution scene target, then one composite pass writes to the back buffer (`desktop/Carbon.Desktop.Rendering/PostProcessing/WorldPostPipeline.cs`, class summary lines ~6-11, ADR-041). The scene target size is tied to the viewport and recreated only on resize.
- Verified: `TextureFilter.Nearest` exists for "pixel art and 2.5D retro aesthetics" (`graphics/Carbon.Graphics.OpenGL/Textures/TextureFilter.cs:11-13`); `RenderTarget2D` exists (`graphics/Carbon.Graphics.OpenGL/Textures/RenderTarget2D.cs`).
- Verified: all art is declarative vector (`resources/art/README.md`: "0% ảnh raster"). Rendering vectors into a low-res target and nearest-upscaling gives a pixel look WITHOUT abandoning the vector pipeline or adding PNG assets.
- Verified: quality tiers live in `desktop/Carbon.Desktop.Rendering/PostProcessing/GraphicsQuality.cs:9` and `GraphicsQualityPolicy.cs`.
- Latest ADR is ADR-050 → this change needs ADR-051 (visual style shift, AGENTS.md rule 5).

> Scope: `docs/adr/`, `desktop/Carbon.Desktop.Rendering/PostProcessing/`, `desktop/Carbon.Desktop.Rendering/Camera/`, `desktop/Carbon.Desktop.Rendering/Hud/UiSettings*.cs`, `tests/desktop/`.

=== PROMPT START ===

# ROLE
Client Rendering Engineer (post-processing / camera).

# GOAL
A `PixelArt` render mode (ON by default) where the world is rasterised at an integer down-scale of the window (pixel size 3 at 1080p; choose `max(2, round(windowHeight / 360))`), upscaled with nearest filtering, with camera position snapped to the low-res pixel grid so sprites don't shimmer. HUD/text stay full-resolution and crisp.

# TASKS
1. Write `docs/adr/ADR-051-pixel-art-render-mode.md` (Status: Accepted; follow `carbon-docs-style`): context (owner wants pixel look), decision (low-res scene target + nearest + camera snap, vector art kept), consequences (outline thickness ≥ 1 low-res pixel, light map scale, screenshots), alternatives rejected (hand-drawn PNG sprites — violates 0% raster rule and needs ADR + asset pipeline).
2. `WorldPostPipeline`: allocate the scene target (and light map at the same low-res size or half of it) at `viewport / pixelSize`, sampled with `TextureFilter.Nearest` in the composite. Vignette/dither/bloom must use low-res coordinates so they look pixelated, not smooth. Keep 0 per-frame allocations; recreate only on resize or mode/pixelSize change.
3. Camera: when pixel mode is on, round the world→screen translation to whole low-res pixels (`Camera/`); entity positions are NOT rounded in simulation, only the view matrix.
4. Settings: add `PixelArtMode` (bool, default true) and `PixelScale` (Auto, 2, 3, 4) to `UiSettings` + persistence via `UiSettingsStore`, and a toggle row in `SettingsModalWidget` (localized keys in `resources/localization/` for every existing language file).
5. Minimum line width: when pixel mode is on, clamp outline/line thickness in the vector rig/item renderer to ≥ 1 low-res pixel in world units so outlines never disappear.
6. Tests `tests/desktop/.../PixelArtModeTests.cs`:
   - `AutoPixelScale_1080p_Is3`, `AutoPixelScale_720p_Is2`, `AutoPixelScale_2160p_Is6`
   - `CameraSnap_PixelMode_TranslationIsMultipleOfPixel`
   - `CameraSnap_Off_TranslationUnchanged`
   - `UiSettings_PixelArtMode_DefaultsTrue_AndRoundTrips`

# CONSTRAINTS
- No server/contracts/engine changes; `graphics/` changes only if a missing capability (e.g. setting sampler filter on an existing `RenderTarget2D`) is strictly required.
- Must not break screenshot/capture tooling; captures should honour the mode.
- Follow `csharp-style`, `performance-aot`, `carbon-docs-style`, `testing-style`, `review-gates`. Zero warnings. Never ask; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] ADR-051 exists with Status Accepted.
- [ ] 6 named tests pass.
- [ ] Toggling `PixelArtMode` off restores previous full-res behaviour (existing post-pipeline tests unchanged and passing).
- [ ] `dotnet build`/`dotnet test tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, no new failures.
- [ ] Commit `[exec/11]`; draft PR to `master`, with a screenshot if headless capture works (else issue link).

=== PROMPT END ===
