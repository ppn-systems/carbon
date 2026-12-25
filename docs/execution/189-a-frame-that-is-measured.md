# 189 — A frame that is measured: CI draws the game as players see it and guards what a frame costs

> **Type:** test
> **Scope:** `desktop`, `tools`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop/Diagnostics/**`
> - `graphics/Carbon.Graphics.OpenGL/Abstractions/IGraphicsDevice.cs`
> - `graphics/Carbon.Graphics.OpenGL/Device/GraphicsDevice.cs`
> - `tests/graphics/Carbon.Graphics.OpenGL.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/**`
> - `.github/workflows/ci.yml` (only the smoke job)
> - `docs/performance.md`
> - `docs/art/look.md` (only rule 10)
> - `docs/art/graphics-quality.md` (only rule 8)

## Context

Round after round makes the picture richer, and nothing measures the whole of it. Read on master `ac83da2f`; check before you act.

1. **No test runs a whole frame.** `WorldSceneRenderer.Render`, `WorldActorRenderer`, `WorldEntityOverlayRenderer` and a whole HUD frame have neither an allocation test nor a limit for vertices. One change can break core rule 4 there unseen; the last round found two such places by reading (a perishable in the bag, an open trade window).
2. **CI draws only Low.** `tools/screenshots/smoke.sh` names no quality and the runner draws with llvmpipe, whose default is Low. Pixel art, light map, bloom, haze and biome particles never run in CI.
3. **The budget cannot be proven as written.** `docs/art/look.md` rule 10 asks for +0.3 ms p50, and runs of one build differ by 1 to 5 ms on software OpenGL. `docs/art/graphics-quality.md` rule 8 names a baseline of 9–12 draws and 2.7–5.1 ms, `docs/performance.md` 14–20 draws and 13–34 ms at High. Draw calls, vertices and bytes are the numbers that repeat.
4. **Things nobody ever sees in a capture:** a boat with its sail, the fishing line, a lightning strike, the ring of a duel, the flags of a war on the ground, the airship's flight, the pools of a rift, the dust of a jump.
5. **Small faults of the capture tools.** `capture.sh` holds the branch for `CARBON_COMPANION_MAIL` twice, the second can never run. `planted_grove` names no biome and shows the plaza of the hub. `filmstrip.sh` does not find the bundled GLFW the way `capture.sh` does. The convexity test in `VectorArtCatalogTests` reads the polygons of the root array only, not those in views, clips, open shapes, stages and remnants.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **The real client is the measure.** `[FrameStats]` already logs a window of a running client, and `tools/screenshots/graphics_perf.txt` holds eight scenes for comparing two builds by hand; both stay. It also gets the vertices of a frame, counted where the draw calls are counted. The smoke job draws `lush_plains` at High and `smoke_pair` at Low as today, and at High one village at night and one fight; the captures keep their check for a blank frame.
- **Budgets are data with one owner:** `tools/screenshots/frame-budgets.json` holds for each measured scene the draws, vertices and bytes of a frame. A script `check_frame_stats.py` with a self-test (like `check_frame.py`) reads the last full window and fails with the number, the budget and the sentence that says what to do: spend less, or raise the budget in the same pull request with the reason. Milliseconds are printed and never judged. A budget is the measured value plus a fifth, rounded.
- **The figures must repeat.** If draws, vertices or bytes of one build differ by more than a tenth between five runs, find out why and make the scene stand still (time of day, weather, monsters away, seed) before you set a budget.
- **Zero bytes for what we draw, in a test.** One test draws whole frames of `WorldSceneRenderer` over the headless GL (as `GeometryCapture` does) with a small world that holds what a real one does: figures of each kind, trees, water, a house, a fire, loot, a hit, rain, night; at Low, Medium and High. A second one draws whole HUD frames with a filled model. After warming up they allocate nothing. The worlds and models are plain classes of the test project, not substitutes, which allocate on every call.
- **Bytes that you find are yours when the fix is small and its file is free.** Files that open branches rewrite are not free: `WorldActorRenderer.cs`, `WorldSceneRenderer.cs`, `HudOverlayRenderer.cs` and what prompts 140, 144, 146, 173 and 183 declare. For those write down class, line and bytes in the pull request, keep the test exact with a named allowance per class (never a sum over everything), and open one issue that lists them.
- **CI time.** The smoke job stays under its 12 minutes with room: at most 3 minutes more than today. Prompt 133 adds a step to the desktop job of `ci.yml`; you touch the smoke job only.
- **The texts agree.** Rule 10 of look.md and rule 8 of graphics-quality.md name draws, vertices and bytes as the budget and point to the file with the numbers; milliseconds are for comparing two builds on one machine, each run three times. `docs/performance.md` says how to read the log.

## Tasks

1. Vertices in the device counter and in the log, with tests.
2. The check script with its self-test, the budgets, the smoke scenes. Show in the pull request that the check fails for a budget set too low.
3. The two whole-frame tests, then what they find.
4. The missing scenes: one scenario each, beside related lines (never at the end of the file), at most eight new ones. Look at every picture with the Read tool. What looks wrong goes into the pull request as a list for the next round, with the picture; do not fix the drawing here. Where a scene cannot be staged with what the tool has, say so instead of adding a debug path to the game.
5. The small faults of the tools.
6. The convexity test reads every polygon of a file. Art that fails is fixed by splitting the polygon, with the picture unchanged.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No forwarding member, no setting for an older version.
- Zero warnings and no suppression. Python tools run with `python3 -I` and need nothing but what the smoke job installs.
- No change to what the player sees, apart from the split polygons, which look the same.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The smoke job measures four scenes, three of them at High; a table in the pull request gives five runs of each.
- [ ] Adding one draw call or one allocation per frame to the world renderer turns a test or the check red; say how you tried it.
- [ ] Bytes that remain are listed by class and line, with the issue.
- [ ] The new scenes were looked at; the list of what looks wrong is in the pull request.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
python3 -I tools/screenshots/check_frame_stats.py --self-test
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/smoke.sh
tools/ci/verify.sh --merge-master
```

## Out of scope

- Making the picture cheaper or prettier; the drawing of the new scenes.
- Comparing pictures with stored ones.
- A frame budget in milliseconds as a gate.
