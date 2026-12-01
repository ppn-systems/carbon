# Prompt #27 — Restore the Pixel Art / Pixel Scale settings (undo PR #272)

## Findings & Evidence
- Owner request: "mở lại setting pixel" — bring back the Pixel Art toggle and Pixel Scale options removed by PR #272 (squash commit `0439fbf6`, "chore(desktop): remove pixel-art graphics settings, pixel look always on [exec/20]").
- Before #272: `UiSettings.PixelArtMode`/`PixelScaleChoice`, persisted as `pixel_art`/`pixel_scale`, Settings modal row, `settings.pixel_art` localization, wiring in `WorldGameplayScene` → `WorldSceneRenderer.PixelArtMode/PixelScaleChoice` → `PixelArtPolicy.Resolve` (ADR-051).

> Scope: same files #272 touched (desktop Hud/Settings, WorldSceneRenderer, PixelArtPolicy, WorldGameplayScene, localization en/vi, ADR-051, tests).

=== PROMPT START ===

# ROLE
Client UI Engineer.

# GOAL
Pixel Art (on/off, default ON) and Pixel Scale (Auto/2/3/4) are back in Settings and persisted, working with everything merged after #272.

# TASKS
1. `git revert 0439fbf6` on a new branch; resolve conflicts against current master (later PRs touched settings modal, renderer, localization). Keep later features intact.
2. Default stays ON + Auto. Old settings files without the keys load with defaults; files with the keys load their values.
3. Amend ADR-051 again: toggle restored per owner request (date), and remove the "always on" note.
4. Restore/adjust tests (toggle round-trip, defaults, Auto scale tests) — all green.
5. Settings rows must follow the owner UI rule: short labels only, no explanatory sentences.

# CONSTRAINTS
- Concurrent prompt #26 touches rendering/size guards — merge origin/master on conflicts, no force-push.
- Follow `csharp-style`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later.

# DEFINITION OF DONE (DOD)
- [ ] Pixel Art + Pixel Scale visible in Settings, persisted, applied live.
- [ ] `dotnet build/test tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, all pass.
- [ ] Commit `[exec/27]`; draft PR `feature/restore-pixel-art-settings`.

=== PROMPT END ===
