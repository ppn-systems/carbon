# Prompt #2 — HUD modals open/close with an eased fade + scale transition

## Findings & Evidence
- Verified: modal visibility is plain booleans — `HudUiState.HasActiveModal` (`desktop/Carbon.Desktop.Rendering/Hud/HudUiState.cs:79-80`) ORs `ShowPlayerModal`, `ShowForgeModal`, `ShowSettingsModal`, `ShowWorldMapModal`, `Trader is not null`, `Repair.IsOpen`.
- Verified: `HudModalRenderDispatch` (`desktop/Carbon.Desktop.Rendering/Hud/HudModalRenderDispatch.cs:27-60`) chooses which modal to draw directly from those booleans — there is no per-modal progress value, so every window pops in/out on a single frame.
- Verified: `HudOverlayRenderer.Render(...)` (`desktop/Carbon.Desktop.Rendering/Hud/HudOverlayRenderer.cs:589`) already receives `float frameDt`, so a time-driven transition can be stepped without new plumbing.
- Verified precedent for frame-stepped smoothing: `CombatFeedbackTracker.StepGhostRatio` (`desktop/Carbon.Desktop.Rendering/Feedback/CombatFeedbackTracker.cs:61`).
- Suspected: modal widgets draw via `GeometryBatch`/`SpriteBatch` with absolute colours; the executor must find the least invasive way to apply an alpha multiplier and a centre-anchored scale (e.g. a backdrop dim + panel offset/scale), and report which approach was used.

> Scope: `desktop/Carbon.Desktop.Rendering/Hud/`, `tests/desktop/Carbon.Desktop.Tests/`

=== PROMPT START ===

# ROLE
Client UI / Motion Engineer (Carbon desktop HUD).

# GOAL
When any full-screen modal opens it fades + scales in (0.92 → 1.0 scale, 0 → 1 alpha) over 0.16 s with ease-out-cubic; on close it reverses over 0.12 s with ease-in-cubic before disappearing. The screen backdrop dim behind the modal follows the same progress.

# TASKS
1. Create `desktop/Carbon.Desktop.Rendering/Hud/ModalTransition.cs`: a small `struct` (or sealed class owned by `HudUiState`) holding `float Progress` in `[0,1]`, `bool IsOpening`, and:
   - `void Step(bool wantOpen, float frameDt)` — advances toward 1 at `1/0.16` per second when opening, toward 0 at `1/0.12` per second when closing; clamps.
   - `float Alpha` — `EaseOutCubic(Progress)` while opening, `EaseInCubic(Progress)` while closing.
   - `float Scale` — `0.92f + 0.08f * Alpha`.
   - `bool IsVisible => Progress > 0f`.
   Pure math, no allocations, no GL calls.
2. Own one `ModalTransition` in `HudUiState`; step it once per frame in `HudOverlayRenderer.Render` with `wantOpen = HasActiveModal` and the given `frameDt`.
3. Keep the last active modal kind rendering while the close transition plays (so the panel animates out instead of vanishing). Input/hit-testing must stay tied to the real booleans (a closing modal must NOT accept clicks).
4. Apply `Alpha` to the modal backdrop dim and the panel, and `Scale` around the viewport centre, in `HudModalRenderDispatch` (or the narrowest shared point). Do not rewrite individual modal widgets beyond what is required to accept an alpha/scale.
5. Respect reduced motion: if `UiSettings` already has a reduce-motion / animation toggle, use it to set Progress instantly; if none exists, do NOT add one (no speculative settings).
6. Add tests in `tests/desktop/Carbon.Desktop.Tests/ModalTransitionTests.cs`:
   - `Step_OpenFor160ms_ReachesFullProgress` (Progress == 1, Alpha == 1, Scale == 1)
   - `Step_OpenFor80ms_IsPartialAndEasedOut` (0 < Progress < 1 and Alpha > Progress)
   - `Step_CloseFor120msFromOpen_BecomesInvisible` (IsVisible == false)
   - `Step_LargeFrameDt_ClampsToRange` (frameDt = 5 → Progress == 1, never > 1)
   - `Scale_AtZeroProgress_Is092`

# CONSTRAINTS
- Do NOT modify files outside `desktop/Carbon.Desktop.Rendering/Hud/` and `tests/desktop/`.
- `graphics/` and `server/` untouched; no wire changes.
- Zero per-frame allocations (no lambdas/closures/LINQ in the step or render path).
- Follow `csharp-style`, `testing-style`, `carbon-engine-ecs`, `review-gates` skills. Zero warnings.
- Do not ask questions; if blocked, open a GitHub issue describing the blocker and continue as far as possible.

# DEFINITION OF DONE (DOD)
- [ ] `ModalTransition.cs` exists with `Step`, `Alpha`, `Scale`, `IsVisible`.
- [ ] All 5 named tests exist and pass.
- [ ] Closing a modal keeps it drawn until Progress reaches 0, but `TryHitTestCloseButton` / modal click handling returns false while closing.
- [ ] `dotnet build tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, 0 errors.
- [ ] `dotnet test tests/Carbon.Desktop.Tests.slnx -c Release` → no new failures.
- [ ] Commit prefixed `[exec/2]`; draft PR to `master`. PR body states how alpha/scale was applied.

=== PROMPT END ===
