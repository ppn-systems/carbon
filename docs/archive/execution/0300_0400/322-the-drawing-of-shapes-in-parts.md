# 322 — The drawing of shapes, in parts

> **Type:** refactor
> **Scope:** desktop, tools (one benchmark)
> **Depends on:** 285, 304 (both merged)
> **ADR:** none (ADR-111 applies; ADR-043, ADR-051 and ADR-063 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.VectorArt/Rendering/**`
> - `desktop/Carbon.Desktop.VectorArt/Animation/{CompiledVectorRig,CompiledVectorAnimation,BonePose}.cs`, new files in that folder
> - `desktop/Carbon.Desktop.VectorArt/Characters/PartPainter.cs`, `desktop/Carbon.Desktop.VectorArt/CompiledPropArt.cs`
> - `tools/benchmarks/**`, `desktop/Carbon.Desktop.VectorArt/Carbon.Desktop.VectorArt.csproj` (the benchmark may see internals)
> - `tests/desktop/Carbon.Desktop.Tests/**` (new files; existing ones where a name changed), `tests/architecture/Carbon.Architecture.Tests/RigPartTests.cs`
> - `docs/performance.md` (one table row)
> - Caller edits only: `desktop/Carbon.Desktop.VectorArt/{Items,Characters,Compilation}/**`, `desktop/Carbon.Desktop.VectorArt/CompiledItemVectorArt.cs`, `desktop/Carbon.Desktop.Rendering/**`, `desktop/Carbon.Desktop.Hud/{Repair,Build,Common}/**`, `desktop/Carbon.Desktop/Menu/Backdrop/**`, `tools/screenshots/Carbon.ScreenshotTool/Sheets/**`

## Context

A picture is a list of `CompiledVectorShape`: ellipse, rectangle, polygon, capsule, line, ring. Two classes turn a shape into triangles: `RigShapePainter` (518 lines) into the batch of a frame, `VectorMeshBaker` (382) into the mesh of a chunk. Prompt 143 took hair, face, armour and held items out of the rig renderer. What it left, read on master ac4b4c29:

**`RigShapePainter`** is five things: which shapes of a rig a pass takes (`DrawPassShapes`, 18 parameters); the colour of a shape (palette, far side, flash, tint, rank, fade); the form of each of the six kinds; the drawing of an item, by two methods; and the anchor of a shape for the light sweep.
- Where a shape lies (pivot, pose, origin, two scales, cosine and sine) goes through every method as seven or eight loose values. `PartPainter` keeps the same values as fields.
- Sine and cosine of the bone are computed again for each shape of a prop, though all share one pose; `RigTilt.Rotate` computes those of the tilt again for each **vertex**.
- `DrawPassShapes` asks `isSouth`, `isSide`, `isNorth` and repeats the switch of `CompiledVectorShape.IsSeenFrom(RigView)`. `RidePainter` turns a view into three booleans for it, and copies its bones because the method wants a writable span.
- "Draw this list at one place" is a loop over `DrawShapeAt` in seven files: `VectorPropRenderer` (several times), `CampScenery` (twice), `RepairDetail`, `BuildCardsView`, `StructureIcon`, `FestivalDecorationPainter`, `FootprintArt`. `RepairDetail.DrawAnvil` is `StructureIcon.Draw` written again.

**`VectorPropRenderer`** (638 lines) is four things: how a prop stands (its number from its place, variant, size, mirror, foot, crown, boxes, lean); the marks of damage and the shine; the drawing of trunk, crown, stump, sapling and falling prop; and its light.
- Where the crown hangs is worked out three times (`TryGetCrownDrawing`, `CrownBox`, `DrawFalling`).
- `BaseOf` goes over every point of every shape to find the foot, on each call of `StandOf`: three times or more a frame for one tree, though the art never changes. "Does it start with its shadow" is asked at four places of the same art.
- `Tinted` builds a new `CompiledVectorShape` per crown shape and frame. Its constructor derives both shade bands (HSV there and back), also for a line that has none.

**`VectorMeshBaker`** has the switch over the six kinds twice, `StampTileShapes` and `StampFootprintShapes`, with the quad and the fan twice below them. They differ in how a point is placed (mirrored in a tile, or turned over a footprint) and in little things nobody chose: a rectangle that is not turned costs four vertices in one and six in the other; `Bend` counts in one only (no shipped structure has it).

**`VectorRigRenderer`** (404 lines) composes the pose from eight sources (clip, cross-fade, legs, upright, hurt, springs, lean, jump) and then orders about twenty layers. `DrawPortraitRig` works out the view by itself, beside `RigPoser.ViewOf`.

**`CompiledVectorRig`** (420 lines) is the data of a rig, and besides the sampling of a clip and the mixing of poses: `SampleClip`, `NormalizedTime`, `BlendFrom`, `ApplyAdditive` and `Lerp` are static and touch no rig. `MountPose` and `MountChoreography` call them on the rig's type for want of a better place.

**A fault in it.** A fast rig without a `run` clip leans backwards, to the east **and** to the west. `RigTilt` turns a head to the right for a positive angle, after mirroring; the art faces east; and `DrawEntityRig` gives the mirrored rig `+` and the other `-`. ADR-063 says forward. At their normal speed the shipped monsters stay under the 1.3 times their walk where the lean begins, so it shows on hasted or unusually fast ones only.

`tools/benchmarks` has no benchmark that draws. `HeroFigureBudgetTests`, `DeathAndFallBudgetTests` and `WorldFrameAllocationTests` hold bytes and vertices or draw calls, not time.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one value says where a shape lies.** Pivot, pose, origin and scales, with the sines of bone and tilt computed once when it is made. It answers where a design point lands. A list of shapes in one pose makes it once, a rig once per bone or shape, whichever measures better. `PartPainter` holds it in place of its fields. It lives on the stack.
- **D2, colour and form are two classes.** One answers what fill, outline and shading a shape has under palette, far side, flash, tint, rank and fade, in today's order. The other is the only place that turns the six kinds into triangles for a batch; it knows no palette, rig, item or prop. The crown's brightness becomes an input of the colour, so `Tinted` goes and bands are derived only for a fill that is drawn with them.
- **D3, a list at one place is one call**, used by props, structures, festival, camp and HUD. The loops of the seven files go; the anvil uses `StructureIcon`. The two methods for items become one with the size as a scale; an untinted icon is the empty tint.
- **D4, the pass of a rig** is a class of its own that chooses shapes (view, cape, raised arms, headgear) and hands them on. It takes a `RigView` and read-only bones, asks `IsSeenFrom`, and gets what stays the same during one figure as one value, so that the renderer's calls differ in what they mean. `DrawPortraitRig` asks `RigPoser.ViewOf`.
- **D5, pose first, then layers.** Composing the bones leaves `DrawEntityRig` for a class of `Animation/` or `Characters/` that draws nothing and is tested by its bones. The order of the layers stays in the renderer, readable from top to bottom.
- **D6, sampling belongs to the clip.** `SampleClip` and `NormalizedTime` go to `CompiledVectorAnimation`, blending and adding to the poses. `CompiledVectorRig` keeps its data, its copies (`Without`, `Bust`) and its look-ups.
- **D7, a prop in parts**: how it stands, the marks of damage, the drawing, the light. How it stands is a value made once per call; crown, boxes, snow and falling all ask it where the crown hangs. **The foot and the contact shadow of a body are measured when the art is made**, by `CompiledPropArt`, with the formula of today.
- **D8, the baker has one switch.** Both entries give it a placement (tile with mirror, or footprint with turns) and it reduces each kind once. A rectangle that is not turned costs four vertices everywhere. The bend stays with tiles.
- **D9, live and baked stay two.** The frame draws 12 corners, shade bands and its own thinnest line; the ground 10 corners and flat colours with corners of its own. One painter for both would change pictures or add a virtual call per vertex. They share the unit circle and nothing else.
- **D10, left alone, on purpose**:
  - `GeometryBatch` (521 lines): one duty, a third of it comments. Prompt 212 took buffer, circle and band clipping out. Cutting device from shapes would leave a front of forwarding members for a hundred callers.
  - `CropArt` (464 lines): a table of 25 pictures and the one question which of them a plot shows. It is long as a list is long.
  - The long constructors of `CompiledVectorShape`, `CompiledVectorRig` and `CompiledPropArt`: they carry what one art file says, not services.
  - The signature of `DrawEntityRig`: some fifty calls, some in files other branches change.
- **D11, the lean goes forward**, both ways. It is the only change of a picture here, in a commit of its own, with a test over east and west that looks at where the head lands. Correct the comment beside it.
- **D12, everything else is the same picture.** In a frame: same vertices, colours, indices and order, bit for bit. In a baked mesh: same colours and order of shapes, corners within 0.001 world units, never more vertices.
- **D13, two kinds of record.** Bit-for-bit hashes compare before and after on one machine and serve the pull request; they do not stay in the suite, because sines may differ between platforms. What stays are counts and corners within 0.001 for a small set of cases.

## Tasks

1. Before any split, on the old code:
   - a recorded run through `HeadlessGeometry` that keeps a hash per case: every rig in three views, mirrored too (idle, walk, attack, hurt, cross-fade, busy hands, upright, jump, fade, flash, both phases, night), heroes with armour and each kind of held item; every prop at each growth stage and damage stage, falling, struck, mirrored; every structure as icon and as ghost in four turns; every item plain, forged and enchanted; each with an art pixel of 0 and 1.5;
   - a recorded bake of every biome detail (mirrored too) and every structure in four turns, kept per shape as vertex count, colour and its set of corners, compared within 0.001;
   - a benchmark, `ShapeDrawingBenchmarks`: an armed hero, twenty monsters, a wood of forty trees with crowns, a baked chunk's worth of details. It links `tests/shared/HeadlessGl.cs` as the tests do (which needs unsafe code allowed in the project). `tools/benchmarks/README.md` gets its row, and its last sentence, "using public APIs only", names this exception. Write its table for the base.
2. D1 to D3, then D4, D5, D6, D7 and D8, each its own commit that deletes the old code. Hashes are never written again in these commits.
3. D11, with its test failing before. Only the hashes of leaning rigs may change.
4. The benchmark again, the frame figures, and the pages of `tools/screenshots/filmstrip.sh` compared byte for byte with the base.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. A class with a constructor for services takes at most seven parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no virtual call or delegate per shape or vertex.
- Nothing allocates in a frame. Buffers of corners stay on the stack.
- The painters of `RigPartTests` still never reach back into the renderer; the list there names the new files.
- Zero warnings, no suppression, no new package or project, no change of art, wire or settings.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The recorded run and bake of task 1 did not change, except the leaning rigs of D11 and fewer vertices for rectangles of D8, each listed.
- [ ] `git grep -nE "case VectorShapeKind.Capsule" -- desktop/Carbon.Desktop.VectorArt/Rendering` finds two places: the painter and the baker.
- [ ] `git grep -n "DrawShapeAt" -- desktop` finds nothing outside `Carbon.Desktop.VectorArt`; `git grep -nE "isSouth|Tinted\(" -- desktop/Carbon.Desktop.VectorArt/Rendering/VectorPropRenderer.cs desktop/Carbon.Desktop.Rendering/World/Actors/RidePainter.cs` finds nothing.
- [ ] No class split here has more than 300 lines, and no private method of them more than ten parameters.
- [ ] The benchmark shows time equal or lower (within its error) in all cases and 0 bytes; both tables are in the pull request.
- [ ] `CARBON_FRAME_STATS=360` over `tools/screenshots/graphics_perf.txt`, three runs of base and branch: draws and bytes equal, vertices equal or lower, `cpu_ms` p50 inside the spread of the base. `frame-budgets.json` did not change.
- [ ] The filmstrip pages are byte-identical, or the page and its reason are named.
- [ ] The pull request shows types and lines before and after, and what was not run. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*ShapeDrawing*'
tools/ci/verify.sh --merge-master
```

## Out of scope

- Any other look, the art files, how fast an actor must be to lean, the painters of hair, face, armour, cape and overlays beyond the value of D1, `GeometryBatch`, `CropArt`.
- `BaseOf` takes a rectangle as centred, though it hangs from its corner, and halves the end of a line: the foot of shrine, brazier, trap, mushrooms and palm is measured 3.5 to 6 units off. Keep the numbers. Other faults you find: list them in the pull request, do not repair them.
