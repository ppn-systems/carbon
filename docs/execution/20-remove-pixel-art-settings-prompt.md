# Prompt #20 — Remove the Pixel Art graphics settings (pixel look always on, auto scale)

## Findings & Evidence
- Owner request: remove the pixel-art graphics setting.
- Verified: `UiSettings.PixelArtMode` / `PixelScaleChoice` (`desktop/Carbon.Desktop.Rendering/Hud/UiSettings.cs:52,58`), persisted as `pixel_art` / `pixel_scale` (`:104-105`, parsed `:170-173`); toggle row in `SettingsModalWidget.cs:163,492,509` (`settings.pixel_art`, localized `resources/localization/en.ini:519` + vi); wired into the renderer at `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs:347-348` → `WorldSceneRenderer.PixelArtMode/PixelScaleChoice` (`WorldSceneRenderer.cs:134,137,264`) via `PixelArtPolicy.Resolve`.
- Coordinator decision: the pixel-art look (ADR-051) stays ALWAYS ON with Auto pixel scale; only the user-facing settings go away. `NineSliceUiSkin.PixelScale` (UI scale) is unrelated — do not touch.

> Scope: `desktop/Carbon.Desktop.Rendering/Hud/`, `desktop/Carbon.Desktop.Rendering/World/`, `desktop/Carbon.Desktop.Rendering/PostProcessing/`, `desktop/Carbon.Desktop/Scenes/`, `resources/localization/`, `docs/adr/ADR-051-pixel-art-render-mode.md`, `tests/desktop/`.

=== PROMPT START ===

# ROLE
Client UI Engineer.

# GOAL
No Pixel Art / Pixel Scale options exist in Settings or the settings file; the world always renders in pixel-art mode with the Auto pixel scale.

# TASKS
1. Remove `PixelArtMode` and `PixelScaleChoice` from `UiSettings` (properties, save lines, parse cases). Old settings files containing `pixel_art` / `pixel_scale` must still load (ignore unknown keys) — add a test.
2. Remove the Settings modal row(s), their click handling and index shifts; remove `settings.pixel_art` (and any pixel-scale keys) from every localization file.
3. Renderer: drop the `PixelArtMode`/`PixelScaleChoice` setters and the wiring in `WorldGameplayScene`; `PixelArtPolicy` resolves Auto only (keep the auto formula from ADR-051). Delete now-dead code paths for "pixel mode off" only if nothing else (e.g. capture tooling) needs them; otherwise keep an internal constant.
4. Amend ADR-051: "pixel mode is always on; user toggle removed per owner request (date)".
5. Update/remove tests that covered the toggle and default; keep `AutoPixelScale_*` tests.

# CONSTRAINTS
- Desktop only; no engine/server/wire changes. Zero warnings. Follow `csharp-style`, `testing-style`, `review-gates`, `carbon-docs-style`.
- Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] `grep -rn "PixelArtMode\|PixelScaleChoice\|settings.pixel_art" desktop resources` returns nothing.
- [ ] Old settings file with `pixel_art = false` loads without error and pixel mode is still on (test).
- [ ] `dotnet build`/`dotnet test tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, no new failures.
- [ ] Commit `[exec/20]`; draft PR to `master`.

=== PROMPT END ===
