# 217 — Boats one would sail in, and a line that hangs from the tip of the rod

> **Type:** feat
> **Scope:** `desktop`, `resources`
> **Depends on:** 144, 146, 188
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/BoatRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Boats/**`
> - `desktop/Carbon.Desktop.Rendering/World/FishingLineRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Fishing/**`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/**`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `desktop/Carbon.Desktop.Abstractions/World/FishingView.cs`
> - `desktop/Carbon.Desktop.Networking/Player/FishingSession.cs`
> - `resources/art/boats/**`
> - `resources/art/mounts/**`
> - `resources/art/items/wood_rod.cvg.json`
> - `resources/art/items/iron_rod.cvg.json`
> - `resources/art/items/crystal_rod.cvg.json`
> - `resources/art/items/wood_boat.cvg.json`
> - `resources/art/items/sail_boat.cvg.json`
> - `resources/art/characters/**`
> - `tools/audit/art_entries.py`
> - `tools/screenshots/**`
> - `tests/desktop/**`
> - `tests/architecture/**`
> - `docs/art/**`
> - `docs/boats.md`
> - `docs/fishing.md`
> - `docs/screenshots/**`

## Context

Prompt 188 made horse, wolf and stag into art: files with a part behind and a part in front of the rider, three views, a seat, a gait that follows the distance. The two boats are still what they were: `BoatRenderer` draws a flat brown shield of seven points that turns under a standing hero.

Seen in captures and read on 3e2868d4 (the branch of prompt 188):

- The hero stands on the plank, not in a boat: no side rises before the legs, nothing is held, nobody rows. The held boat's item picture is the only hint of what it is.
- The sail is two pale triangles beside a mast of 60 units, without a yard, folds or shade. The mast stands at the bow, but `DrawFront` draws the sail over the sailor when they sail up the screen, where the bow is the farthest point, and `DrawBehind` puts it behind them when the bow is nearest: the order is the wrong way round, and its comment says the opposite of the code.
- The nameplate lies across mast and sail.
- The wake is eight thin smooth lines tied to the boat, not to the water: it turns with the hull like a tail.
- Whether a boat has a sail is asked by its item code (`SailBoatCode`), so a boat of a mod is always the wooden one.
- The fishing line starts at a fixed offset from the hero (`playerPos + (toward.X * 14, toward.Y * 6 - 16)`), in open air beside the rod. The float is a smooth egg as large as a head, with a smooth ring. The rod has no `heldRest`, so it hangs across the angler's face.
- The line goes out and comes in without any motion: it is there or it is not. `FishingStatus` names the fish of a catch (`ItemId`), but `FishingView` drops it.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

NAME: "Warm lantern, night glass". A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. It extends `docs/art/hud-ui.md` (night glass) and keeps ADR-051 (pixel grid) and ADR-068 (night darkness).

1. TWO LAYERS, NEVER MIXED. World = square art pixels on one grid (one art pixel = GeometryBatch.MinLineThickness, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. Smooth = panels, text, light map, fog, vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. LIGHT COMES FROM THE UPPER LEFT. Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet #121628, never pure black.
3. SHADE BY HUE. Light bands turn to warm yellow, dark bands to blue-violet. Every material has at most 3 values plus outline.
4. OUTLINE. Figures, items and props have a one-pixel near-black outline (#0F172A or #141824). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. PALETTE. UI: glass #0B0F18, hairline white alpha 30, ember #D67A3E (the action or the active thing), text #ECF0F5, muted #98A3B4, brass #E0CA98, good #60A880, warning #BE9C62, bad #BC4C52. World: saturated focus (fire #FF9A3C, waystone #6FC8FF) on calm ground. Rarity: #5CB868, #4C92E6, #B068E2, #EEA034.
6. SILHOUETTE FIRST. Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. MOTION HAS WEIGHT. Anticipate, strike, settle. UI enters in 160-220 ms (ease-out-back, s = 1.4) and leaves in 110-150 ms (ease-in). Positions snap to whole pixels. ReduceMotion stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. ReduceFlashes scales white flashes to 35 % and turns pulses into a steady state.
9. SHAPE OF THE UI. One plate, one text scale set (UiMetrics), 8 px grid, right edges at vw-16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline. No ornament.
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new draw call per frame, at most +0.3 ms CPU p50 on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

**A boat is art, like a mount**

- Boats use the format, the compiler and the painter of the mounts: a part behind the sailor, a part in front, three views, a point where the sailor stands, a shadow, listed in a catalogue by item id. If the names of those types then say too little (`CompiledMountArt`, `TryGetMount`), rename them for what both are, and do not copy them. What is a boat is asked from the item (`BoatSpeed`), what it looks like from the catalogue; `SailBoatCode` and the drawing by hand go. An art file without an entry, an entry without a file and a boat item without art are refused as for mounts, and the modding document says so.
- **Wooden boat:** about 30 cells long and 12 wide from the side, clinker planks in three browns (#5E3B22, #96623A, #C08A54), a pale rim, one thwart, a coil of rope in the bow, two oars. **Sailing boat:** 38 cells, darker planks with a cream stripe, a small foredeck, a tiller, a mast of 44 cells with boom, one fore-and-aft sail of canvas in three values with two seams and a brown patch, a pennant in ember. The two are told apart in solid black, and so are bow and stern.
- The near side of the hull covers the sailor to the knee in all three views. They stand aft: at the tiller of the sailing boat, between the oars of the wooden one.
- The sail stands beside the sailor, never over them: in the side view it fills the space between the mast in the front third and the sailor aft; in the front and back views it swings out to the lee side (+X, `WindField`). Head, hands and nameplate stay free in every view. The draw order follows the depth of the mast.
- **Hands.** Two clips of the hero's rig, made as 188 made `ride` and `ride_side`: `row` (both hands on the oars, body leaning into the stroke) and `steer` (one hand on the tiller, looking ahead). The held item is not drawn in the hand on board.

**It moves like a boat**

- The stroke of the oars follows the distance, as the gallop does: one stroke every 46 units, blades in the water for its first 55 %, then feathered and forward. Two drops of water fall from each blade. The sail fills with speed and gust from a slack to a full belly in three pictures; the boom lies still at rest.
- At rest the hull bobs one cell in 2.6 s and carries the sailor with it. Under way the bow lifts one cell; starting, the stern dips first; stopping, it settles in 0.3 s. A turn heels the hull by one cell, away from the turn.
- **The wake belongs to the water.** At the bow two curls of foam of three to four cells; behind, marks of broken cell runs that stay where the boat was, widen from the beam to twice the beam and are gone after 0.9 s, so that a turn leaves a curved wake. A fixed table holds the marks of the nearest boats; it allocates nothing and forgets boats that are gone. At rest one broken ring every 2.6 s. The hull has a line of light cells where the water touches it, and an ellipse with a hard edge under it.
- **Boarding** takes 0.22 s: the hull rises from the water with a ring while the sailor hops, stepping off runs it backwards. Use the mount's change if it fits without a flag for boats; if not, a class beside it.
- Reduce Motion: no bob, heel, hop and stroke, the wake fades in place. Low: the hull and one picture of sail and oars, no foam, no wake.
- Everybody sees the same: the sailor's own boat and another player's are drawn by one path.

**Fishing**

- `HeldRestStyle` gets the rod (`heldRest` = `rod` in the three rod files): over the shoulder, tip up and behind, clear of the face, in all views. With a line out both hands hold it before the body, the tip up and forward toward the float.
- The line starts at the tip of the rod as it is drawn: `CompiledItemVectorArt.TipPoint` through the pose of the held item, which the weapon's trail already uses. It is drawn where the figure is drawn, by the class that knows the pose; the call in `WorldEffectsPass` goes. The line is one art pixel wide in steps, #ECF0F5 with alpha 160, hangs in a curve while waiting and is straight when a fish pulls.
- **Cast:** when the server says that the line is out, the rod whips forward and the float flies in an arc of 0.3 s and lands with a ring. **Waiting:** a float of 5 by 7 cells, ember above and cream below with an outline, bobs one cell; a broken ring every 2.4 s. **Bite:** it goes under by three cells and jerks, quick rings, the rod tip bends down by 12 degrees and the line is tight, a mark in cells above the float in brass that pops in at 1.3 times its size and settles; with Reduce Flashes it does not blink. **Caught:** the fish itself, drawn from its item art, leaps from the float into the hero's hands in 0.35 s with a few drops; `FishingView` carries the item the packet names. **Missed or called off:** the line is wound in, 0.2 s.
- What is drawn tells nothing that the server has not said: no fish shadow comes nearer before a bite.
- Other players' rods rest and are held in the same way. Their line is not known to the client and is not drawn.

**Who does what**

- The time of a change, a stroke, the wake's marks and the float's motion are pure functions or small tables apart from the classes that draw. `BoatRenderer` ends as a painter of catalogue art or goes; whether somebody is on board stays one question in one place, asked by footing, diver lights and presenters as today.

## Tasks

1. Take the captures named below before you change anything.
2. Boats first (art, catalogue, order, clips, motion, wake, boarding), then the rod and the line, each commit green.
3. Take the captures again at High and Low and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/boats-and-a-rod/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update `docs/boats.md`, `docs/fishing.md`, the art documents and the modding guide.

Captures:

- New scenarios, before and after: each boat sailing right, left, up and down, one at rest, one at night, one in rain, a turn as a frame series, boarding as a frame series, another player's boat beside one's own; a cast, a wait, a bite and a catch as frame series from the shore and from shallow water; the rod at rest in three views. English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high.
- A film page: both boats in three views and in solid black, four moments of a stroke, three fillings of the sail, the float's life.

## Tests

- The mast's side of the sailor decides the order: bow away from the camera is drawn before the figure, bow toward it after, and no cell of the sail covers the sailor's head in any view.
- Two speeds, one distance: the same number of strokes.
- The marks of the wake keep their world position while the boat turns, are gone after 0.9 s, and the table never grows.
- The line begins at the drawn tip of the rod within one art pixel in all eight directions, with each rod and while the hero bobs on a boat they cannot fish from (nothing is drawn there).
- The float's life: cast, wait, bite, catch, miss, each from the packet alone; the caught item is the packet's.
- Every item with `boatSpeed` has art, every file an entry; a rig without a needed clip is refused with its name.
- With Reduce Motion the pose at two times is equal; on Low no foam and no wake.
- Ten boats and one line allocate nothing per frame (`AllocationProbe`).
- `BoatVoyageTests`, `FishingSessionTests` and `DeepLightTests` stay green.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): one effect, one class, named after what it shows. A class that only answers when and how strong is apart from the one that draws. No new partial file of a large type.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- Draw from what the client already receives: no wire, server or balance change.
- No allocation per frame, no new package, no new project, no picture painted by hand.
- Decoration that needs chance takes it from a hash of place and time, never from the public world seed.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist, the one call in `WorldEffectsPass`) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] Nothing of the hull, the sail or the float is drawn by hand-made shapes in code any more, apart from foam, line and rings.
- [ ] Frame figures before and after are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/ci/verify.sh --merge-master
```

## Out of scope

- Rules of boats and fishing, passengers, cargo, boats left on the water, fighting from a boat.
- Telling the client about other players' lines.
- Wading, swimming and diving.
- Water itself: waves, shore and lakes.
