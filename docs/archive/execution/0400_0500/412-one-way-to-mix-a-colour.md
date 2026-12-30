# 412 — Mix colours and dither in one place

> **Type:** refactor
> **Scope:** desktop/rendering
> **Depends on:** none
> **Declared paths:**
> - `graphics/Carbon.Graphics.Batching/Common/**`
> - `desktop/Carbon.Desktop.Rendering/**`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `desktop/Carbon.Desktop.Ui/**`
> - `desktop/Carbon.Desktop.Hud/**`
> - `desktop/Carbon.Desktop/**`
> - `tests/desktop/**`
> - `tests/graphics/**`
> - `docs/execution/412-one-way-to-mix-a-colour.md`
> - `docs/archive/execution/0400_0500/`

## Context

Every new painter brought its own way to mix two colours. A repair to one never reaches the others, and the same is true of the 4 by 4 dither.

## Findings

- Verified: about twenty static methods named `Mix`, `Lerp`, `Blend`, `Mixed` or `Lighten` mix two `ColorRgba` by a share, in Rendering, VectorArt, Ui, Hud and `Carbon.Desktop`; find them with `grep -rnE "static ColorRgba (Mix|Lerp|Blend|Mixed|Lighten|Darken|Shade)\(" desktop graphics`. Some keep the first colour's alpha, some force 255, some mix it. Some clamp the share, some do not.
- Verified: `CellCanvasShapes.Dither` takes `Math.Abs(x % 4)`, so left of and above cell zero the pattern is mirrored. `TerrainShader.DitherCell` takes `& 3` and tiles.
- Verified: the 4 by 4 order stands in `CellCanvasShapes` and again in the shader text of `TerrainShader`, and `TerrainShader.DitherCell` and `SnowCell` parse the text "0.25" at every call.
- Suspected: islands of the flight, its sky and the moon use negative cells, so the mirrored seam can be seen there.

## Tasks

1. Record, in a test, the result of each mixing method for shares 0, 0.3, 0.5 and 1 and colours with alpha below 255.
2. Put the mixing beside `ColorRgba`: one arithmetic, with the alpha rule told by the method's name. Replace each copy whose results stay equal byte for byte. Leave one that differs and name it in the pull request.
3. Let shader and painters take the dither order and the offset from one constant, with no parsing at a call.
4. In a commit of its own (`fix`), let `Dither` tile over negative cells, with a test that fails on the old code.

## Constraints

- The plausible wrong result: one mix for all that changes the alpha of a glow or rounds otherwise, so that pictures shift by one step. Another: a clamp that hides a share a caller overshoots on purpose; look at the callers.
- Refactoring only: nothing a player sees or an operator reads changes, except where a task says so. No recorded hash, golden or picture is written again.
- By the owner's word: no version number rises, no other game is named, and locally only an incremental Release build, the tests named below and the architecture tests run. `tools/ci/verify.sh` is not run; CI does the rest.
- No abstraction beyond the tasks, no forwarding member under an old name, no guard or limit loosened.
- Prompts 409 (`server/`) and 410 (`desktop/Carbon.Desktop.Networking/`) run beside this one. Do not touch those directories.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker, not an ad-hoc change.

## Definition of done

- [ ] The recorded results pass unchanged after the replacement.
- [ ] The grep above finds no private copy whose arithmetic equals the shared one.
- [ ] `Dither(x, y, c)` equals `Dither(x + 4, y + 4, c)` for x and y from -8 to 8.
- [ ] The rendering tests that compare recorded geometry or pixels pass with no changed expectation, except where task 4 explains it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- The hash functions and the snapping to art pixels: their copies round and mix differently, and joining them would move decals and edges.
- Faults found on the way: list them in the pull request.
