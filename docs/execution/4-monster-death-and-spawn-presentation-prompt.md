# Prompt #4 — Monster death collapse + spawn fade-in (client presentation only)

## Findings & Evidence
- Verified: on `EntityDespawn` the client deletes the entity immediately — `MultiplayerSession.OnEntityDespawn` (`desktop/Carbon.Desktop.Networking/Session/MultiplayerSession.Packets.cs:893-904`) calls `_remoteEntities.TryRemove(...)`, so a killed monster vanishes on the same frame it dies.
- Verified: no monster rig in `resources/art/monsters/*.cvg.json` (17 files) has a `death` or `hurt` clip — only `idle`, `walk`, `attack*`.
- Verified: `EntityDespawn` (`contracts/Carbon.Contracts.Entities/S2C/EntityDespawn.cs:15-22`) carries only `NetworkId` — no reason field. The last known `RemoteEntityView.CurrentHealth`/`MaxHealth` (`desktop/Carbon.Desktop.Abstractions/World/RemoteEntityView.cs`) is the only client-side signal for "died" vs "left AoI".
- Verified: `VectorRigRenderer.DrawEntityRig` (`desktop/Carbon.Desktop.Rendering/VectorArt/VectorRigRenderer.cs:29-47`) has `hitFlash` and a stretch path (`:55-57`) but no opacity parameter.
- Verified: remote monsters are drawn in `WorldActorRenderer` (`desktop/Carbon.Desktop.Rendering/World/WorldActorRenderer.cs:388`).
- Verified: spawn (`OnEntitySpawn`, `MultiplayerSession.Packets.cs:866`) also pops in on one frame.

> Scope: `desktop/` (Networking, Rendering, Abstractions) and `tests/desktop/`. No contracts/server/wire change.

=== PROMPT START ===

# ROLE
Client Rendering / Game-Feel Engineer (Carbon desktop).

# GOAL
Killed monsters play a 0.55 s death collapse (white flash → squash down to 0.15 height, tilt 25°, fade to 0) with a small dust burst at the feet instead of vanishing; newly spawned monsters fade/scale in over 0.25 s. Monsters that merely leave AoI (health > 0 at despawn) still disappear instantly.

# TASKS
1. Add `float opacity = 1f` to `VectorRigRenderer.DrawEntityRig` and multiply every emitted colour's alpha by it (default path must produce byte-identical output when `opacity == 1f`).
2. In `MultiplayerSession.OnEntityDespawn`: if the removed entity is `EntityKind.Monster` with `MaxHealth > 0` and `CurrentHealth <= 0`, move a snapshot of its last `RemoteEntityView` into a bounded "dying" buffer (fixed capacity 32, preallocated, oldest dropped) with `ElapsedSeconds = 0`. Expose it read-only through the existing world read-model interface (add a member to the abstraction in `desktop/Carbon.Desktop.Abstractions/World/`). Advance and expire entries in the same per-frame step that already decays `HitFlashTimer` (`MultiplayerSession.cs:789-791`).
   - Edge: if a kill's health update arrives after despawn ordering is unknown, also treat `CurrentHealth <= MaxHealth * 0.02f` as dead. Document this choice in a code comment.
3. Add pure static `MonsterDeathPose` in `desktop/Carbon.Desktop.Rendering/VectorArt/Animation/`: `Sample(float t)` with `t` in seconds → `(float HitFlash, float ScaleY, float TiltRadians, float Opacity)`:
   - 0–0.08 s: HitFlash 1, ScaleY 1, Opacity 1.
   - 0.08–0.55 s: ease-in-cubic toward ScaleY 0.15, Tilt 25° (sign from facing), Opacity 0, HitFlash 0.
   - ≥ 0.55 s: Opacity 0 (caller drops entry).
4. Add pure static `MonsterSpawnPose.Sample(float ageSeconds)` → `(float Opacity, float Scale)`: ease-out-back from (0, 0.85) to (1, 1) over 0.25 s. Track spawn age per remote monster on the client (set on first `OnEntitySpawn` only, not on re-entry updates for an existing id).
5. `WorldActorRenderer` draws dying entries with `MonsterDeathPose` (reusing `idle` clip frozen at its last time), and live monsters with `MonsterSpawnPose`. Spawn a one-shot dust burst at the feet when a dying entry starts, reusing the existing `JumpDustEffect` / debris particle path (`Feedback/DebrisParticleSystem.cs`) — no new particle system.
6. Tests in `tests/desktop/Carbon.Desktop.Tests/MonsterDeathPresentationTests.cs`:
   - `MonsterDeathPose_AtZero_IsFullFlashFullOpacity`
   - `MonsterDeathPose_AtEnd_IsInvisibleAndSquashed` (t = 0.55 → Opacity 0, ScaleY 0.15 ±0.01)
   - `MonsterSpawnPose_After250ms_IsFullyVisible`
   - `EntityDespawn_KilledMonster_EntersDyingBuffer` (fake session/feed; health 0 → buffer count 1)
   - `EntityDespawn_HealthyMonster_DoesNotEnterDyingBuffer`
   - `DyingBuffer_After600ms_IsEmpty`

# CONSTRAINTS
- No changes to `contracts/`, `server/`, `engine/`, `graphics/` or any wire packet.
- Zero per-frame heap allocation (fixed-capacity buffer, no LINQ/closures in render/step).
- Players' existing death screen and remote-player dead pose must be unchanged.
- Follow `csharp-style`, `carbon-engine-ecs`, `performance-aot`, `testing-style`, `review-gates`. Zero warnings.
- Do not ask questions; if blocked, open a GitHub issue and continue as far as possible.

# DEFINITION OF DONE (DOD)
- [ ] `DrawEntityRig` has `opacity` param; existing call sites compile unchanged.
- [ ] All 6 named tests pass.
- [ ] Dying buffer capacity is a `const int` = 32 and is allocated once.
- [ ] `dotnet build tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, 0 errors; `dotnet test` same slnx → no new failures.
- [ ] Commit prefixed `[exec/4]`; draft PR to `master`. If `HeroImpactFilmstrip`/screenshot tooling exists, attach a before/after capture in the PR body; otherwise state why not.

=== PROMPT END ===
