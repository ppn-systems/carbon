# 402 — Decode effect sheets away from the frame

> **Type:** perf
> **Scope:** `desktop/rendering/effects`
> **Depends on:** none; 401 runs in parallel in `World/Terrain/`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Effects/`
> - `desktop/Carbon.Desktop.Rendering/World/Passes/SpriteVfxPass.cs`
> - `tests/desktop/Carbon.Desktop.Tests/`
> - `tools/benchmarks/`
> - `tools/screenshots/Carbon.ScreenshotTool/Sheets/`
> - `docs/technical/performance.md`
> - `docs/adr/ADR-048-*.md`
> - `docs/execution/402-effects-ready-before-they-play.md`
> - `docs/archive/execution/0400_0500/`

## Context

The first time an effect plays, usually the first blow of a fight, the frame stops to read and decode its picture.

## Findings

- Verified: `SpriteVfxLibrary.TryGet` opens the file, decodes the PNG, halves the frames in pixel-art mode and uploads the texture, all in the frame that first asks. A sheet is tried once.
- Verified: the class summary says why: loading all sheets at world entry would hold large buffers. That reason stands.
- Suspected: a first use costs several to tens of milliseconds. Measure it for the largest and a middle sheet.

## Tasks

1. Time a first use, for the largest and a middle sheet, before and after.
2. Read, decode and halve on a background thread, and upload on the loop thread, within a small bound of uploads a frame. Decoded pixels are let go after the upload.
3. Decide which sheets are asked for before they are needed (for example those of the weapon in hand and of the monsters in view), without holding every sheet. An effect whose sheet is not ready yet starts late or is left out; say in the code which, and why.
4. Split loading from the lookup, so that the library stays one thing: which clip is ready. `LoadedClip` has nine constructor parameters; give it a shape within seven.
5. Tests: a missing or broken file is tried once and never throws in the frame; a disposed library leaves no job and no texture; the halved frames are the same bytes as before; a lookup in steady state allocates nothing.

## Constraints

- Graphics calls stay on the loop thread.
- An effect that carries a warning to the player (a boss's tell) may not silently disappear: `CasterWarningTests` hold what warns.
- The screenshot tool draws sheets at once and needs them ready: it must still get them.
- At most seven constructor parameters, no partial file as a split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.
- Measure `master` and the branch alternately on the same machine, at least three times each, and put both tables with their spread in the pull request. A gain smaller than the spread is no gain: leave that part out and say so.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The pull request shows the frame time of a first use, before and after.
- [ ] The tests of task 5 pass and fail when the change is reverted.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New effects, other frame rates, the art itself.
- `WorldSceneRenderer` and `SpriteBatch` (open pull requests).
- Faults you find on the way: list them in the pull request, do not repair them.
