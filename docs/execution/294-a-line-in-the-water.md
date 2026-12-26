# 294 — A line in the water

> **Type:** feat
> **Scope:** desktop
> **Depends on:** 166 part 2, 223 part 2, 263, 279
> **ADR:** none (ADR-083, docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Fishing/**`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/LocalActorPresenter.cs` (where it calls the cast)
> - `desktop/Carbon.Desktop.Rendering/Overlays/**` (new files for the plate of a catch; callers only otherwise)
> - caller edits only: `desktop/Carbon.Desktop.Rendering/World/Actors/WorldActorRenderer.cs`, `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs` (they hand the catch to the plate), `desktop/Carbon.Desktop/Gameplay/Audio/WorldSoundProbe.cs`
> - `desktop/Carbon.Desktop.VectorArt/CompiledItemVectorArt.cs`, `desktop/Carbon.Desktop.VectorArt/Characters/HeldRest.cs`, `desktop/Carbon.Desktop.VectorArt/Characters/EquippedItemPose.cs`
> - `desktop/Carbon.Desktop.VectorArt/Characters/RigPoser.cs`, `desktop/Carbon.Desktop.VectorArt/Rendering/HeldItemRenderer.cs`, `HeldTip.cs`, `VectorRigRenderer.cs` (the held item only)
> - `desktop/Carbon.Desktop.Audio/WorldSoundDirector.cs`, `desktop/Carbon.Desktop.Audio/WorldSoundFrame.cs`, `desktop/Carbon.Desktop.Audio/AudioCueIds.cs`, `resources/audio/audio.json`
> - `resources/art/characters/**`, `resources/art/items/*_rod.cvg.json`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/Carbon.ScreenshotTool/Fishing*.cs`, `tools/screenshots/scenarios.txt`, `tools/screenshots/README.md`
> - `docs/fishing.md`, `docs/audio.md`, `docs/art/look.md`, `docs/screenshots/**`

## Context

Fishing works and is dull to watch. The pictures of today are the `fish_*` scenarios and the film page `fishing` of `--showcase` (`FishingFilmstrip`).

- **What the client knows** (`FishingView`, from `FishingStatus`, own cast only): `Waiting`, `Bite`, `Caught`, `Missed` or `Cancelled`, the tile of the float, and the fish only with `Caught`. The wait is 4-12 s by rod, a fifth less in rain, the window of a bite 1.5 s. There is no phase for a nibble, a pull or a broken line, and nothing says when the bite will come or which fish pulls.
- **The line does not start at the end of the rod.** `CompiledItemVectorArt.FindTip` looks at the second point of a capsule only, not of a line. The wood rod's tip is taken as (6.8, -6.2) while its shaft ends at (10, -7.6); iron (7.25, -6.66) for the same end. `Line_BeginsAtTheDrawnTip_EveryWay` passes because the rod is drawn through that point too.
- **The rod crosses the face** of a hero seen from the side who carries it at rest (`HeldRest`, film page, column "rest").
- A bite turns the whole rigid rod by 12 degrees. The line hangs or is straight with nothing between. The float bobs one cell. A catch is the item's icon flying to the hands in 0.35 s; no name, no rarity. Every end without a fish looks the same: the float comes back.
- The only sound of the cast's own is `move_splash` at the bite; a fish that fits the bag adds the ordinary gain sound.
- `FishingScene` has 14 constructor parameters and `FishingChoreography` decides clip, angle, flight, reel, leap, bite and dip in one method. `LocalActorPresenter` owns it, while the text over the world is drawn later, by `WorldEntityOverlayRenderer`.
- A cast reaches 6 tiles, 128 cells. `FishingLinePainter` draws one quad a cell: at that reach some 600 vertices for the line alone.
- Fish are `common`, `uncommon` or `rare` in the item catalog; `rarity.*` words exist in both languages.
- The scenario `fish_wait_shore` gave no capture on master while the other `fish_*` scenarios did. The client's log ends after it reached the beach, with no failure line. The cause is not known. One to check: `FishingCaptureDriver` never repeats a cast the server refused; it waits up to frame 20000, and `capture.sh` ends the client after 150 s.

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

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, the rod has one end.** The tip is the farthest drawn point, the far end of a line included. Line, bend and trail start there. Among the other shipped items only the tip of `token_hung_kings` moves by this rule.
- **D2, held right.** In all four directions, at rest and with a line out, no cell of the rod covers the face. At rest it lies on the shoulder behind the head; with a line out it points over the water.
- **D3, one story of a cast.** A pure function of the phase before, the phase now, its age and the motion options says which moment it is (throw, wait, nibble, bite, lift, hold, empty, got away, called off) and how far along. Pose, float, line, water and catch each have their own class that reads it; `FishingScene` gives way to small values of at most seven parameters.
- **D4, the cast.** The rod goes back, whips forward, the float flies an arc (0.45 s) and lands in a ring with 4-6 drops and a quiet splash.
- **D5, waiting.** The float bobs; the line hangs slack. Nibbles are the client's own picture: not before 2.5 s, then every 2-4 s from a hash of tile and count, the float twitches twice by one cell with a tiny ring, no sound, no mark. A nibble never looks like a bite: a player who reels on it gets nothing. The sentence of docs/fishing.md that nothing on screen says more than the server has is changed to say that a nibble is only a picture and no sign of the bite.
- **D6, the bite** is the loud moment: the float goes under, a crown of drops, quick rings, the mark over the float (its shape is 279's), the splash, and within 0.15 s the line is taut and trembles. The rod's outer part bends toward the water, and the line starts at the bent end; forge sheen and enchant aura follow the bend. A shadow of one size circles under the float: the fish is not known yet.
- **D7, the lift**, on `Caught`: a shadow by rarity (common 10 x 4 cells, uncommon 14 x 5, rare 18 x 7, #121628 alpha 90) is drawn in, the rod still bent; the fish breaks the water and arcs to the hero.
- **D8, the catch is held up** for 1.4 s above the head with both arms, the rod out of sight, its item picture large enough to tell the species, and a small plate with its name and the rarity word, meaning in a 3 px bar; a rare one has a few glints. Walking or a new cast ends it at once.
- **D9, three ends without a fish**, told apart by the phase before. `Missed` while waiting: the line comes in with a bare hook. `Missed` after a bite: the line snaps, the rod springs straight, the loose end curls back and the float drifts off and sinks. `Cancelled`: the line goes slack and is wound in quietly. The notices stay as they are.
- **D10, sounds** are clips that ship today; a new cue over existing files is allowed. One per landing, bite, lift and snap; no sound at a nibble. The landing is heard when the float is seen to land: its delay comes from D3's class through `WorldSoundProbe`, not from a second constant.
- **D11, calm and cheap.** ReduceMotion: no arc, nibble, tremble or drops; float, line, mark, shadow and held fish stand still. ReduceFlashes: no glints. Low: rod, line, float, mark, held fish and its plate only. At most 700 vertices a cast besides hero, rod and plate, also at full reach (draw the line in runs), held by a test; no new draw call, 0 bytes a frame, all on the 1.5 unit grid.

## Tasks

1. Before anything else, record today: find why `fish_wait_shore` gives no capture and fix it if the cause is in the capture tool (else report it), then take all `fish_*` captures and the film page on the base. Then the tests, red first where they name a fault:
   - Line_starts_at_the_far_end_of_every_rod
   - Rod_never_covers_the_face_in_four_directions (rest, wait, bite; both bodies)
   - A_nibble_is_smaller_than_a_bite_and_never_comes_early
   - A_lost_fish_an_early_reel_and_a_call_off_look_different
   - The_shadow_grows_with_rarity
   - A_held_catch_ends_when_the_hero_walks
   - Reduced_motion_holds_float_and_line_still
   - A_cast_through_every_moment_allocates_nothing_in_a_frame
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size and as film strips, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and one night:
   - the eight `fish_cast|wait|bite|catch` scenarios and `rod_rest_down|side|up`
   - new, placed beside the other `fish_` lines: `fish_nibble`, `fish_lift`, `fish_empty_hook`, `fish_got_away`, `fish_night_wait`; the driver casts again after `Missed`, which must not happen in the two shots of a lost fish
   - the film page with every moment east, west, north and south, and the three rarities
4. The rules of this prompt that last, in `docs/art/look.md`; "What one sees" in `docs/fishing.md` (arc of 0.3 s, the ends, the nibble as the client's own picture) says what holds now; the new captures in `tools/screenshots/README.md`, a new cue in `docs/audio.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111; partial files are no split): when something shows is apart from the class that draws it, and a rule stands once.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it, no constructor over seven parameters.
- The server decides everything. No wire, stored-form or server change; no client timer ever changes what a press does.
- The boat, its sail and wake, the water on a body and the shape of the bite mark are 279's.
- 0 bytes per frame in steady state; measured with `CARBON_FRAME_STATS` on `fish_wait_shore` and `fish_bite_shore` against the base.
- Zero warnings, no suppression, no new package or project, no picture painted by hand.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] `fish_wait_shore` gives a capture, or the pull request states the cause.
- [ ] Reduce Motion, Reduce Flashes and Low do what D11 says, each with a test or a capture.
- [ ] The pull request shows the pictures of task 3, the frame figures of base and branch, and what was not run.
- [ ] No existing assertion got weaker; each one changed by a decision is named. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Seeing another player fish (the server tells the angler only)
- Odds, times, the reel window, new fish, rods or sound files
- The shore itself (263), the hands' other acts (223)
