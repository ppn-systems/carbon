# 212 — The batches hold what the game draws, the scene director one scene

> **Type:** refactor
> **Scope:** `graphics`
> **Depends on:** 181, 189 (either order; two files shared), 205
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `graphics/Carbon.Graphics.Batching/**`
> - `graphics/Carbon.Graphics.OpenGL/States/**`
> - `graphics/Carbon.Graphics.Scenes/**`
> - `graphics/Carbon.Graphics.Fonts/Layout/**`
> - `graphics/Carbon.Graphics.Fonts/Rendering/**`
> - `graphics/Carbon.Graphics.Ui/NineSlice/**`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/TerrainShader.cs`
> - `tests/graphics/**`
> - `tests/desktop/Carbon.Desktop.Tests/Fakes/**`
> - `tests/desktop/Carbon.Desktop.Tests/HeadlessGeometry.cs`
> - `docs/screenshots/batches-without-spare-parts/**`

## Context

`GeometryBatch` (565 lines) and `SpriteBatch` (462 lines) draw every frame of the client, and both carry parts that no program uses. Read on master 75a2d963; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

- Every method of both batches takes a `depth`. No caller passes one: it is 0 in each vertex. Depth testing is off everywhere: all four product callers of `GlStateCache.SetDepthStencilState` pass `DepthStencilState.None`; `DepthRead`, `DepthReadWrite`, `BlendState.AlphaBlend` and `CurrentDepthState` stand only in tests, and two scenes clear a depth buffer that nobody writes.
- In a chunk mesh the same third number is no depth at all. `TerrainShader` reads it: above 0 how far a vertex bends in the wind (`ChunkMeshBuilder.BendAboveFoot`), -1 and -2 the two kinds of ground. The name hides that.
- `SpriteBatch.Begin` takes a shader nobody passes; `DepthSortMode.BackToFront`, both flips of `SpriteEffects` and the `layer` of `Draw` have no caller (seven calls pass `SpriteEffects.None`). `RenderSorted` and `RenderUnsorted` are the same forty lines, once with an index in between.
- `DrawCircle` and `FillRadialGradient` each hold two ways to walk a circle: a table up to 63 points and a turning step above it.
- `DrawRectangle` draws four lines from corner to corner. The four outer corners stay open and the inner corners are painted twice. With a frame of 2 pixels, or one that is half transparent (the ring of a pressed control, the chat field, the building ghost), both can be seen.
- `SceneDirector` keeps a list of scenes that never holds more than one: `PushScene`, `PopScene` and `SceneCount` are called by tests only.
- Nine test files read private fields of the batches by name, each with its own copy.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Two coordinates.** `VertexColor` and `Vertex2D` hold a `Vector2`, their shaders read a `vec2`, and `depth` leaves every method of the batches, the text renderer, the text layout and the nine slices. The vertices get 4 bytes smaller (16 to 12, 24 to 20).
- **The ground has its own vertex.** `GroundVertex` (position, mark, colour; beside `ChunkMeshBuilder`) is what a chunk mesh holds. Its third number is called what it is: `mark`, with the constants of `TerrainShader` and a comment that names the three meanings once. The parameter `depth` of the builder becomes `mark`.
- **No depth state.** `DepthStencilState` and `SetDepthStencilState` go, and with them the calls and the two clears. OpenGL starts with the test switched off, and nothing switches it on.
- **`SpriteBatch`** loses `customShader`, `BackToFront`, `SpriteEffects` and `layer`. `DepthSortMode` keeps its name and its two used values, so that the hundred calls of `Begin(DepthSortMode.Immediate, …)` stay as they are. One render loop serves both orders.
- **`GeometryBatch`** keeps its methods and loses the bookkeeping: `ShapeBuffer` holds the vertices, the indices and the question whether a shape still fits; `UnitCircle` answers with the points of a circle of n corners, one way for every n the game asks for (largest found: 63 or fewer; check). What a shape looks like stays in `GeometryBatch`, how it is stored does not.
- **An outlined rectangle is one ring**: eight vertices, full corners, no pixel painted twice, the line still centred on the edge. This is the only change of the picture that is wanted.
- **`SceneDirector` holds one scene.** `CurrentScene` is a field; the stack, `PushScene`, `PopScene` and `SceneCount` go. The tests that used the stack to reach a rule that stays (a minimised window draws nothing, a scene is left, unloaded and disposed once) use `ChangeScene`.
- **One reader for tests.** The tests ask one fake for what a batch holds (`Fakes/`, over an `internal` read-only view of `ShapeBuffer` and of the sprite items); no test names a private field any more.
- `MinLineThickness` stays. That it also tells some renderers the quality preset is a fault of those renderers and belongs to another prompt.

## Tasks

1. Tests first, on the old code: for a scene with every method of both batches the recorded quads (positions, colours, texture coordinates, order, draw calls) as they are today; the ring of `DrawRectangle` (red today: its area is not covered once).
2. The dead parts, one commit per type.
3. `UnitCircle` and `ShapeBuffer`, the ring, the one render loop.
4. The two vertices, their shaders and `GroundVertex`; then captures.
5. `SceneDirector`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A class takes in its constructor only what it calls; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback.
- The batches run for every shape of every frame: no allocation, no interface call, no delegate per shape. Measure three scenes of `tools/screenshots` (a day outside, a fight, an open window) with `CARBON_FRAME_STATS=360` before and after, five runs each; a median that is more than 3 percent slower is a reason to stop and say so.
- Compare the captures of ten scenes before and after with a pixel difference. Only frames of `DrawRectangle` may differ. Look at them with the Read tool.
- Prompt 189 changes `IGraphicsDevice` and `GraphicsDevice` (it counts vertices and bytes). Leave both files alone except for a line that must go, and take its version when it lands.
- Keep out: `Carbon.Graphics.Audio`, `Carbon.Graphics.Fonts/TrueType`, `Carbon.Graphics.Windowing` (prompt 213), every widget and renderer of the client apart from the lines that must change with a signature.
- Zero warnings, no suppression, no new package, no new project or layer edge.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists; say which were red on the old code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -nE "\bdepth\b" -- graphics` shows nothing but words about water or colour depth.
- [ ] The pull request shows the types before and after with their lines, the bytes per frame and the frame times before and after, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
