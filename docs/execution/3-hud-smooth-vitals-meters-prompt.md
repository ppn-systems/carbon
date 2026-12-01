# Prompt #3 — Smooth (eased) vitals meters and ghost trail for MP / Stamina

## Findings & Evidence
- Verified: in `desktop/Carbon.Desktop.Rendering/Hud/Inventory/VitalsClusterWidget.cs` only HP has a ghost trail (`:53`, from `CombatFeedbackTracker.LocalGhostHpRatio`). MP (`:58-59`), Stamina (`:63-65`), Food (`:70-76`) and Rest (`:87-89`) pass the **raw** ratio as both fill and ghost, so they snap instantly whenever a server snapshot arrives.
- Verified: HP's fill itself (`hpRatio`, `:52`) is also raw — only the ghost lags.
- Verified: ghost stepping lives in `CombatFeedbackTracker.Update` (`desktop/Carbon.Desktop.Rendering/Feedback/CombatFeedbackTracker.cs:57-61`, `StepGhostRatio`) and runs once per frame with `frameDt`.

> Scope: `desktop/Carbon.Desktop.Rendering/Hud/`, `desktop/Carbon.Desktop.Rendering/Feedback/`, `tests/desktop/Carbon.Desktop.Tests/`

=== PROMPT START ===

# ROLE
Client UI / Motion Engineer (Carbon desktop HUD).

# GOAL
All five vitals meters animate smoothly: the displayed fill eases toward the true value (critically-damped exponential, time constant 0.08 s), and HP, MP and Stamina show a lagging ghost trail on decrease (reusing the existing HP ghost behaviour).

# TASKS
1. Add a small pure helper `desktop/Carbon.Desktop.Rendering/Hud/Inventory/MeterSmoothing.cs` with `static float Approach(float current, float target, float frameDt, float timeConstant = 0.08f)` = `target + (current - target) * MathF.Exp(-frameDt / timeConstant)`; snaps to target when `|diff| < 0.001f`; returns target if `frameDt <= 0` is false-safe (frameDt ≤ 0 → return current).
2. Add a `VitalsDisplayState` (sealed class, held by the tracker or HUD state — choose the narrowest owner that already gets `frameDt` each frame) with displayed ratios for HP, MP, Stamina, Food, Rest and ghost ratios for MP and Stamina. Step it once per frame. Ghosts use the existing `StepGhostRatio` logic (extract/reuse; do not duplicate a second algorithm).
3. `VitalsClusterWidget` draws the displayed (smoothed) ratio as fill and the ghost ratio as ghost for HP/MP/Stamina. Food and Rest use smoothed fill with ghost == fill. Colours/thresholds unchanged.
4. On first frame / after world transfer the display state must initialise to the true values (no sweep from 0 or 1). Expose an explicit `Reset(...)` and call it where the client handles world/character entry if an obvious hook exists; otherwise initialise on first `Step`.
5. Tests in `tests/desktop/Carbon.Desktop.Tests/MeterSmoothingTests.cs`:
   - `Approach_AfterOneTimeConstant_Covers63Percent` (from 1 → 0 with dt 0.08 → ≈0.368 ±0.01)
   - `Approach_ZeroFrameDt_ReturnsCurrent`
   - `Approach_TinyDifference_SnapsToTarget`
   - `VitalsDisplay_FirstStep_InitialisesToTrueValues`
   - `VitalsDisplay_ManaDrop_GhostStaysAboveFill` (after 1 frame of 16 ms following a drop 1.0 → 0.5: ghost > fill > 0.5)

# CONSTRAINTS
- Do NOT modify files outside the scoped directories above.
- Zero per-frame allocations.
- Follow `csharp-style`, `testing-style`, `review-gates`. Zero warnings.
- Do not ask questions; if blocked, open a GitHub issue and continue as far as possible.

# DEFINITION OF DONE (DOD)
- [ ] `MeterSmoothing.Approach` exists with the exact formula above.
- [ ] `VitalsClusterWidget.cs` no longer passes `mpRatio, mpRatio` or `staRatio, staRatio` as (fill, ghost).
- [ ] All 5 named tests pass.
- [ ] `dotnet build tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, 0 errors; `dotnet test` same slnx → no new failures.
- [ ] Commit prefixed `[exec/3]`; draft PR to `master`.

=== PROMPT END ===
