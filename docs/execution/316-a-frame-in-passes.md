# 316 — A frame, in passes

> **Type:** refactor
> **Scope:** desktop, tools (callers only)
> **Depends on:** 169, 285, 294 (they change the same three classes)
> **ADR:** none (ADR-111 D1, D3, D6 and D7 apply; ADR-041 and ADR-051 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer*.cs`, `World/{GroundPass,WorldEffectsPass,WorldLightingPass}.cs`, `World/Passes/**` and `World/Festivals/**` (new), new files in `World/Props/` and `World/Actors/`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/WorldActorRenderer.cs`, `desktop/Carbon.Desktop.Rendering/Overlays/WorldEntityOverlayRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/AmbientLife.cs` and new files beside it, one new file in `PostProcessing/`, `desktop/Carbon.Desktop.Rendering/Camera/**`
> - `desktop/Carbon.Desktop.Hud/{HudOverlayRenderer,HudComposition}.cs`, new files in that folder and in `Inventory/` and `Windows/`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Scenes/InWorld/**` (new)
> - `tests/desktop/**`, `ARCHITECTURE.md`, `docs/performance.md`, `docs/art/ui-audit.md`
> - Caller edits only: the painters under `desktop/Carbon.Desktop.Rendering/**` that take the view as four numbers, `desktop/Carbon.Desktop/Gameplay/**`, `desktop/Carbon.Desktop/Scenes/WorldModalInputRouter.cs`, `tools/screenshots/Carbon.ScreenshotTool/**`, `tests/architecture/Carbon.Architecture.Tests/**` (allowlists)

## Context

Constructors are not the trouble here (four and six parameters). The trouble is what the methods share. Read on master 849373ef:

**`WorldSceneRenderer`** (three `partial` files: 1,027, 478 and 130 lines, about 50 fields). `Render` takes 13 parameters and is about 230 lines. It advances the sky, mood, impacts, lightning and effects, chooses the target, works out the view, and then draws in this order:

1. the terrain, with its own shader;
2. one geometry batch: town sky below, water body, sea bed, glints and moon on the water, foam and waterfalls, sky shadows, haze, what lies on the ground, stains, fields, solid tiles (debug); then **here, in the middle of the batch, props are collected**; tree and prop shadows, remnants, ghost or tile highlight, arenas, moments on the ground, rift pool; **here figures are collected**; wakes, jump dust, houses (shadows, lights, layers), festival decoration, boss omen, figures' shadows and zones; everything that stands, sorted by depth; act cells, building site markers, crowns and leaves, effects in the air, deep lights, weather;
3. sprite effects without glow, the lighting pass, sprite effects with glow;
4. a batch each, only when there is something: the mask around a house, lightning, fireworks;
5. on the screen: one geometry batch and one text batch for plates, bars, numbers, ghost and sites.

- A pass is a private method over all fields, or a class with a long list: `WorldEffectsPass.Draw` takes 18 parameters, `WorldLightingPass.Draw` 16, `WorldEntityOverlayRenderer.DrawGeometry` 21, `GroundPass.DrawActors` 12.
- **The view goes round as four floats in two orders**: `minX, maxX, minY, maxY` in some methods and `minX, minY, maxX, maxY` in others, all `float`, so a swap compiles. It is also rebuilt as a rectangle seven times in this file alone. "Is this chunk in view" stands three times, "is it Low" 25 times.
- Rules without graphics stand among the drawing: how a struck prop looks, how far an actor bends the grass, which light a monster's rank gives, whom a roof covers, whether a land has a look of its own (`HasBiomeLook`, asked by two other classes of the renderer).
- Six static methods (`SwimClip` to `AttackLean`) pass on to six of `WorldActorRenderer`, which pass on to `ActorClipResolver`. Only tests and the picture tool call them. `Render` takes a font and a font set; every caller gives the set's own font as the first.

**`HudOverlayRenderer`** (841 lines) is four things: a constructor of about 150 lines that names every element and registers 23 windows; the frame's model (`Update`: clocks, column, windows, top and left stack); the frame's drawing (`Render`, nine layers, 13 parameters); and a door for others, half of it one-line passes to a part, screenshot previews and members marked "(tests)". Its lists (`HudComposition`, `HudElementPasses`) are good and stay.

**`WorldGameplayScene`** (828 lines, about 50 fields) puts parts together and orders a frame's input. Besides, it leaves the world (task, seconds, "saving" picture, change of scene), carries the session's changes to the two renderers, finds the first place of the camera, knows the zoom of each preset, and copies the settings into the renderer.

**A fault in it.** `Update` ends early in three places: a Controls row waits for a key, the hero is dead, the settings window is open. Each repeats `_session.Update(...)` and `PlaySounds(...)`, and none calls `FlushSessionFeeds`. So while the pause menu or the death screen shows, no notice of the session appears, though the HUD draws the toasts over both on purpose (`CoveredNotices`); of more than 32 the oldest are lost; and a wall somebody builds in view is not drawn until the menu closes.

The still world of `WorldFrameAllocationTests` has a ceiling of 6 draw calls and 0 bytes. `Fakes/FrameRecorder` hashes vertices, indices, bound textures and `glDrawElements`; it does not see `glDrawArrays`, uniforms, blending, viewport, clear or framebuffer.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one value says what this frame is.** Made once after the clocks have moved, read by every pass, written by none: the world and its chunks, the bounds of the view, the camera, hero position, time and frame time, tile size, preset, the player's feel options, sky, sun and wind. It holds data of the frame, no renderer, no service, no batch. A pass takes this value, the batch, the list of lights when it adds to it, and at most what one other pass collected for it.
- **D2, the view is one value** that keeps its four edges and answers whether a chunk, or a place with a margin, is in it. It keeps the edges as computed today: a rectangle of position and size does not give back the same right edge, and a culled chunk would change the picture. Every method of the renderer that takes four floats for it takes the value.
- **D3, first collect, then draw.** Props in view, and figures in view, are collected by one class each, before the scene's batch begins; "who is in view" is asked in one place each. The depth order is a class that takes keys from props, figures and houses and gives them back sorted, figures under roofs included. The sort is not stable, so the keys go in in today's order (props, falling props, the hero, the dying, the others, houses), or equal depths change places. The list of lights keeps its order: a collector holds the lights it found and hands them over at the point of the frame where they are added today, and a painter that adds a light while it draws may go on doing so.
- **D4, the passes**, each a class with one duty: the land (water, foam, shades, haze, what lies on it); shadows and remnants of props; the aim (ghost, highlight); the ground under figures (`GroundPass`); what stands, by depth; crowns and leaves; effects in the air; weather and deep lights; the lighting; strikes and fireworks; the screen. The festival's decoration and hats are painters of their own. Merge or cut finer where the code asks for it, and say why. No common interface and no list of passes: their inputs differ, and the order is worth reading.
- **D5, the order stands once.** `WorldSceneRenderer` keeps the GPU resources, begins and ends the batches, and calls the passes one after the other in one method that fits on a screen and has no rule in it. No second `partial` file is left. Batches begin and end where they do today.
- **D6, rules leave the renderer**: the look of a struck prop, the bend of the grass with its nearest 64 feet, the light of a rank, the light and air of the land under the hero, the choice of the preset. Each is a small class or pure function in the folder of its subject, tested without a device. `HasBiomeLook` goes to `Atmospherics`.
- **D7, the HUD in four**: the elements with their lists, the windows and tabs in their order, the step of a frame, the drawing of a frame. `HudOverlayRenderer` stays as their owner and lends them by name. A member that only passes a call on is deleted and its caller asks the part; what only the picture tool or a test needs is asked of the element it is about. `IInventoryInputHud` is implemented by a class of `Inventory/`. The layers of `Render` keep their order, in one readable place like D5.
- **D8, the scene gives four duties away**: leaving the world; carrying changes and notices from the session to the renderers; where the camera starts and what a zoom preset means (`Camera/`, with `RestingZoom` as the middle preset); the picture of a frame (settings into the renderer, world, prompt, HUD). The order of a frame's input stays in the scene.
- **D9, a frame of the world ends in one way.** The four ends of `Update` become one method: the session moves, its changes and notices are taken, the sounds play. What only one end does between these steps keeps its place there: the death screen follows the death, the living frame moves the camera before the sounds. This repairs the fault above and is the only change a player can see. The early end while the world is being left stays as it is.
- **D10, the picture is the same**, pixel for pixel, on all three presets. Draw calls stay what they are, vertices and bytes too; `frame-budgets.json` does not change.

## How the waiting prompts fit

None of them has to wait for this one. If one has merged, its lines move with their pass; if not, name in the pull request the class that takes them.

- **304** (rain leaves its mark): puddles and prints lie in the land pass, after foam and waterfalls and before the sky's shades. Its memory of the weather moves on with the clocks and is read from the value of D1.
- **313** (an angler is seen): "drawn when they or their float are in view" is one more answer of the class that collects figures, so that class takes a margin and a place, not only an entity.
- **297** (a picture tool in parts): touch in `tools/screenshots` only lines that name a deleted member, and add no entry, sheet or preview.
- **317** (names over the heads) rebuilds `Overlays/**` and gives the overlays one record of the frame. Whichever comes second takes what the other left; if this one is first, change in `WorldEntityOverlayRenderer.cs` the parameters only.

## Tasks

1. Before any change, on the old code: give `FrameRecorder` what it does not see (Context), then record world frames and whole HUD frames at 1280x720: Low, Medium and High; day, night and rain; pixel art on and off; a village seen from outside and from inside a house; a dungeon and the town in the sky; monsters, a dying one, struck, falling and broken props, an aimed tile, a lightning strike, a festival with fireworks, a duel ring; the HUD alone, with a window, dead, dead in a rift, with a chat menu. Let bakes and fades end first, and keep the wall clock (`DateTimeOffset.UtcNow` in the boss omen, the world boss card and the HUD's step) out of the record. Break the order of two passes and see the record fail.
2. The figures of the base: three runs of `graphics_perf.txt` at Low and at High, and the pictures of `smoke_scenes.txt` taken twice, noting which are equal between two old runs.
3. D9 with its tests, red first: `ANoticeInThePauseMenu_ShowsAtOnce`, `ANoticeOnTheDeathScreen_ShowsAtOnce`, `AWallBuiltWhileAMenuIsOpen_IsDrawnAtOnce`. A pull request of its own, merged before the split (ADR-111 D7: a fault is not repaired inside a move).
4. The world, second pull request: D2, D1, D6 with tables for each rule, D3, then one pass per commit, each deleting the old code; last the static methods and the second font.
5. The HUD and the scene, third pull request from the merged second: D7, then D8.
6. Measure again, base and branch in turn, and write the figures into the pull request. `ARCHITECTURE.md` and `docs/art/ui-audit.md` name what moved.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it, no bag of services under the name of a frame or a context.
- At most seven parameters for a constructor or method you write or whose list you change.
- No allocation per frame in steady state: the frame's value is a struct handed on by `in`, the lists are kept, no closures in the frame.
- Nothing is created on the GPU before the first draw (`WorldSceneRendererHeadlessTests`, `HudOverlayRendererHeadlessTests`).
- The orders two things rely on stay: the houses of a frame are followed after the land is drawn, and the sky's ground reads the roofs of the frame before. Where you find another one, pin it in the record, do not repair it.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `WorldSceneRenderer` is one file of at most 400 lines. No other type made or split in `World/` or in the root of `Carbon.Desktop.Hud` has more than 250 lines, caller edits apart, and `WorldGameplayScene` has at most 550.
- [ ] `git grep -nE "float minX, float (maxX|minY)" -- desktop/Carbon.Desktop.Rendering` finds nothing but the value of D2 itself; `HouseSurvey.Refresh`, which `TryGetBuildingAt` also calls for a box around the hero, takes that value too.
- [ ] `git grep -nE "WorldSceneRenderer\.(SwimClip|RestClip|ResolveCharacterClip|ReleaseVfxProgress|ShownAction|AttackLean|HasBiomeLook)"` finds nothing, and the first six are gone from `WorldActorRenderer`.
- [ ] The records of task 1 did not change, and the pictures that were equal between two old runs are equal to the new ones.
- [ ] The three tests of task 3 failed before D9 and pass after it.
- [ ] `WorldFrameAllocationTests`, `HudFrameAllocationTests` and `QuietFrameAllocationTests` pass with their ceilings unchanged, and `tools/screenshots/smoke.sh` passes with `frame-budgets.json` unchanged.
- [ ] The pull request shows `cpu_ms` p50 and p95, draws, vertices and bytes of base and branch, three runs each; p50 is within the spread of the base.
- [ ] The pull request shows types, lines and parameters before and after, and what was not run.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/smoke.sh /tmp/smoke
tools/ci/verify.sh --merge-master
```

## Out of scope

- Any other look, order, colour or budget; new passes, fewer draw calls, shaders, the terrain's baking (299)
- What a painter, element or window does inside; the classes of `Gameplay/**` and how much of the HUD they are given; the order in which a frame's input is asked
- The sheets, previews and drivers of the picture tool (297)
- Faults you find: list them in the pull request, do not repair them.
