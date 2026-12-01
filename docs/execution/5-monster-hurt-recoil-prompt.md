# Prompt #5 — Monster "hurt" recoil (procedural knockback + squash on hit)

## Findings & Evidence
- Verified: none of the 17 rigs in `resources/art/monsters/*.cvg.json` has a `hurt` clip (only `idle`, `walk`, `attack*`).
- Verified: the only per-hit monster reaction is a white flash — `WorldActorRenderer` computes `flash` from `remote.HitFlashRemaining` and `impact.FlashFor(remote.NetworkId)` (`desktop/Carbon.Desktop.Rendering/World/WorldActorRenderer.cs:234-235`); position/scale are untouched.
- Verified: `VectorRigRenderer.DrawEntityRig` already supports a non-uniform stretch via `JumpPoseCompositor.ComputeStretchScale` (`desktop/Carbon.Desktop.Rendering/VectorArt/VectorRigRenderer.cs:55-57`) — a hurt squash can reuse that path.
- Verified: hit timing is available client-side via `RemoteEntityView.HitFlashRemaining` (decayed in `MultiplayerSession.cs:789-791`, 0.16 s window per `WorldActorRenderer.cs:234`).
- Decision: procedural recoil in code (works for all 17 rigs at once) rather than hand-authoring 17 `hurt` keyframe clips.

> Scope: `desktop/Carbon.Desktop.Rendering/`, `tests/desktop/`. No wire/server change.

=== PROMPT START ===

# ROLE
Client Rendering / Game-Feel Engineer (Carbon desktop).

# GOAL
When a monster takes a hit it visibly recoils: pushed 4 world units away from the attacker direction (or opposite its facing if unknown), squashed to (1.12 x, 0.88 y), then springs back within 0.18 s. Bosses (by `Rank`) recoil at 40% amplitude.

# TASKS
1. Add pure static `MonsterHurtPose` in `desktop/Carbon.Desktop.Rendering/VectorArt/Animation/MonsterHurtPose.cs`: `Sample(float hitAge, float amplitude)` → `(float Offset, Vector2 Stretch)` where `hitAge` = seconds since hit, duration 0.18 s; offset peaks 4·amplitude at 0.04 s then eases out (ease-out-cubic) to 0; stretch goes (1,1) → (1+0.12a, 1-0.12a) at 0.04 s → (1,1). Returns zero/identity for `hitAge < 0` or `>= 0.18`.
2. Derive `hitAge` from `HitFlashRemaining` (hitAge = 0.16 − remaining while > 0) or from `ImpactPresenter` if it holds a more precise hit time — pick one, document why.
3. In `WorldActorRenderer` (monster branch only) add the offset along `-facing` (or toward-from-local-player vector when the local player is the attacker within 3 tiles) to `footPos`, and combine the stretch with the existing jump stretch (multiply). Add an optional `Vector2 extraStretch` (default `Vector2.One`) to `DrawEntityRig` if needed; default output must be unchanged.
4. Amplitude: 1.0 normal, 0.4 when `remote.Rank` is a boss rank (see ADR-048 rank enum). Skip recoil while `remote.Attack.IsActive` (don't break wind-ups).
5. Tests `tests/desktop/Carbon.Desktop.Tests/MonsterHurtPoseTests.cs`:
   - `Sample_AtPeak_OffsetIsFour` (hitAge 0.04, a 1 → 4 ±0.05)
   - `Sample_AfterDuration_IsIdentity`
   - `Sample_BossAmplitude_ScalesOffset` (a 0.4 → 1.6 ±0.05 at peak)
   - `Sample_NegativeAge_IsIdentity`

# CONSTRAINTS
- Only `desktop/Carbon.Desktop.Rendering/` and `tests/desktop/`. No `.cvg.json` edits.
- Zero per-frame allocations.
- If prompt #4 (death/spawn, branch `feature/monster-death-spawn-fx`) is already merged to master, build on it; otherwise do not depend on it.
- Follow `csharp-style`, `carbon-engine-ecs`, `testing-style`, `review-gates`. Zero warnings. Never ask questions; open a GitHub issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] `MonsterHurtPose.cs` exists; 4 named tests pass.
- [ ] Players' render path unchanged (no recoil applied for `EntityKind.Player`).
- [ ] `dotnet build tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings/errors; `dotnet test` same → no new failures.
- [ ] Commit `[exec/5]`; draft PR to `master`.

=== PROMPT END ===
