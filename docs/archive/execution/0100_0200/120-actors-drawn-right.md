# 120 — Hats, name plates, legs and dying monsters are drawn right

> **Type:** fix
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/**`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `desktop/Carbon.Desktop.Hud/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

What the client draws on and around actors is misplaced or jumps.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **Festival costume hat is drawn at the monster's feet for Normal-rank monsters (live now: Christmas).** Verified by reading: ActorClipResolver.cs returns 0 for Normal and Boss. WorldSceneRenderer.Season.cs uses it directly, so brim = Y + radius - jump and scale = 1, which is the feet. DyingMonsterPresenter.cs and WorldActorRenderer.cs do apply the fallback; this caller does not.
  Fix to start from: In DrawFestivalCostume, use height = override > 0 ? override : rig.WorldHeight. Optionally multiply by the MonsterSpawnPose scale.
- **Mount legs and Skyhaven petals jump or race because phase = elapsed time x a changing speed.** Verified by reading: MountRenderer.cs computes phase = time * |velocity| * k, and SkyCloudRenderer.cs computes time * windSpeed with a time-varying windSpeed. WorldSceneRenderer.cs only accumulates _animTime and never wraps it. SnapshotInterpolationBuffer.cs lerps remote velocity. The visible effect only occurs while speed or wind is changing; a steady ride looks fine. The amplitude of the wind variation was not measured.
  Fix to start from: Accumulate the gait phase per actor from distance moved, and keep an integrated wind offset (+= windSpeed * dt) for the petals.
- **Name plates and health bars anchor at the wrong height for ranked monsters, pets and mounted players.** Verified by reading: WorldEntityOverlayRenderer.cs uses unscaled rig.WorldHeight, while WorldActorRenderer.cs applies rank and pet scale. The saddle lift is applied in the geometry pass (overlay :165-169) but not in DrawText. A remote player's name is not lifted while the health bar is.
  Fix to start from: Have ResolveHeadCrownWorld use the same height override (with the rig.WorldHeight fallback) and apply MountRenderer.LiftOf inside it. Remove the separate lift in DrawGeometry.
- **A dying monster is drawn on top of everyone and everything standing in front of it.** Verified by reading: WorldSceneRenderer.cs DrawYSortedPass is followed by _actors.DrawDyingMonsters with no depth sort (DyingMonsterPresenter draws every slot directly). It lasts only for the death animation. Roofs and canopies still draw over the corpse.
  Fix to start from: Add a dying-monster GroundSortKey kind collected with its foot Y, and draw it from the Y-sorted switch without allocating.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each finding has a test that fails without its fix, or a proof that it cannot happen.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Biome colours, hit effects and lightning (prompt 136).
