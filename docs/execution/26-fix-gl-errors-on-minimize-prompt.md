# Prompt #26 — Fix `[OpenGL Error] InvalidValue/InvalidOperation` when the window loses focus / is minimized (e.g. opening Task Manager)

## Findings & Evidence
- Owner report: opening Task Manager while playing prints repeated `[OpenGL Error] InvalidValue` and one `InvalidOperation` (logged by `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs:405-410`, which only polls `GetError()` once per frame, so the real call site is unknown).
- Verified: `WorldGameplayScene.Render` (`:345-411`) never skips work when `context.WindowWidth/WindowHeight` are 0 (a fullscreen/borderless window is minimized or its framebuffer becomes 0×0 when Task Manager takes focus).
- Verified: `WorldPostPipeline` guards only target re-creation (`desktop/Carbon.Desktop.Rendering/PostProcessing/WorldPostPipeline.cs:230`, `width == 0 || height == 0`), not the draw/composite path (viewport, uniforms like `uViewport`, light-map half size, pixel-art low-res size `viewport / pixelScale` which can round to 0), nor the HUD/SpriteBatch projections.
- Suspected: glViewport/glScissor/texture or FBO calls with 0 or negative sizes, a stale framebuffer bound after the default framebuffer resizes to 0, or `Matrix4x4.CreateOrthographic*` with 0 → NaN uniforms.

> Scope: `desktop/`, `graphics/` (only if a GL wrapper needs a guard), `tests/desktop/`, `tests/graphics/`.

=== PROMPT START ===

# ROLE
Client Rendering Engineer (OpenGL / Silk.NET).

# GOAL
No GL errors when the window is minimized, loses focus, is resized to 0×0, or restored — on all scenes (menu, character select, world).

# TASKS
1. Diagnose first: enable a debug-only GL error check after each pipeline stage (or `KHR_debug` callback if available) behind `#if DEBUG`, reproduce with a 0×0 / minimized window (Silk `IWindow.WindowState = Minimized`, FramebufferResize to 0) and record which calls fail. Put findings in the PR body.
2. Fix at the root: in the scene manager / main loop skip Update-heavy GPU work and ALL rendering while the framebuffer is 0×0 or the window is minimized (keep networking/simulation ticking); guard every size-derived GL call (viewport, scissor, render-target creation, light map, pixel-art low-res target `max(1, …)`, projections) against 0; on restore, recreate targets once.
3. Make sure focus loss without minimize (borderless fullscreen + Task Manager on top) also produces no errors.
4. Tests: unit tests for size helpers (`PixelArtPolicy`/low-res size never 0, light-map size never 0, projection never NaN at 0 size); a scene test that `Render` with 0×0 makes no draw calls (use existing fakes).

# CONSTRAINTS
- No allocation added to the per-frame path. Follow `carbon-engine-ecs`, `performance-aot`, `csharp-style`, `testing-style`, `review-gates`. Zero warnings.
- Concurrent prompt #27 restores pixel-art settings (touches PixelArtPolicy/settings) — merge origin/master on conflicts, no force-push.
- Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] Root cause documented with the failing GL calls.
- [ ] Minimize/0×0/focus-loss produce no `[OpenGL Error]` lines (describe how verified).
- [ ] Named tests pass; `dotnet build/test` Graphics + Desktop slnx (Release) → 0 warnings.
- [ ] Commit `[exec/26]`; draft PR `fix/gl-errors-on-minimize`.

=== PROMPT END ===
