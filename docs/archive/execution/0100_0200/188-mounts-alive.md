# 188 — Horse, wolf and stag as real animals with a rider in the saddle

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 138, 144, 146, 148, 157, 173
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/Actors/MountRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/MountPresenter.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/RiderSeat.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/MountRiding.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/MountChange.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/ActorFooting.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/LocalActorPresenter.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/RemoteActorPresenter.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/ActorAnimationTracker.cs`
> - `desktop/Carbon.Desktop.Rendering/Overlays/NameplateLayout.cs`
> - `desktop/Carbon.Desktop.VectorArt/VectorArtLibrary.cs`
> - `desktop/Carbon.Desktop.VectorArt/IVectorArtLibrary.cs`
> - `desktop/Carbon.Desktop.VectorArt/CompiledMountArt.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/VectorArtCatalogLoader.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/VectorArtValidator.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/VectorArtValidationSummary.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/MountArtCompiler.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgJsonContext.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/Catalogs/CvgMountCatalogDto.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/Catalogs/CvgMountEntryDto.cs`
> - `resources/art/mounts/catalog.cvg.json`
> - `resources/art/mounts/brown_horse.cvg.json`
> - `resources/art/mounts/brown_horse_front.cvg.json`
> - `resources/art/mounts/grey_wolf.cvg.json`
> - `resources/art/mounts/grey_wolf_front.cvg.json`
> - `resources/art/mounts/forest_stag.cvg.json`
> - `resources/art/mounts/forest_stag_front.cvg.json`
> - `resources/art/characters/base_hero.cvg.json`
> - `tools/screenshots/Carbon.ScreenshotTool/ActorsLootFilmstrip.cs`
> - `tools/audit/art_entries.py`
> - `tests/architecture/Carbon.Architecture.Tests/ResourceTests.cs`
> - `docs/mounts.md`
> - `docs/modding/README.md`
> - `docs/modding/README.vi.md`
> - `docs/screenshots/mount_horse_vi.png`
> - `docs/screenshots/mount_wolf_vi.png`
> - `docs/screenshots/mount_stag_vi.png`
> - `docs/screenshots/mount_other_vi.png`
> - `tests/desktop/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `tools/screenshots/**`

## Context

`MountRenderer` draws horse, wolf and stag in code from ovals and lines (304 lines). Read on commit 3413f824 (master with the approved branches of that hour) and on the heads of prompts 146, 148 (on master now) and 173; line numbers are from 3413f824. In docs/screenshots/mount_wolf_vi.png the wolf is a grey horse with hooves, a rein and a horse's tail; in mount_stag_vi.png the antlers stand in front of the rider's shoulders and beside his face.

Movement: a leg cycle is 57 units long, at riding speed 5.8 to 6.8 cycles a second, a blur; legs jump up to 3.5 units when the animal starts and snap back when it stops (`ActorAnimationTracker` 209, `MountRenderer` 206). A standing animal is a still picture.

The rider stands in the saddle in the idle pose with a painted slate leg (`s_trouser`, 30), whatever trousers he wears, and does not follow the bob of the animal. Animal and rider choose their side by different rules (`MountRenderer.Heading` 94 to 97 against `VectorRigRenderer` 71 to 73), so between 22.5 and 45 degrees off north or south the rider looks sideways and the animal up or down. Getting on, getting off and being thrown happen in one frame.

Faults to fix on the way: the shadow under a mount is a black radial gradient (113) where docs/art/look.md asks for #121628, and a rider has no sun shadow, because `ActorFooting.IsGrounded` is false for riders; the breed comes from the item code in a switch, so a mount of a mod is always a horse although ADR-069 lets mods bring items; in `RemoteActorPresenter` push and squash of a struck figure ignore ReduceMotion; the pictures of docs/mounts.md lie under the dark red veil of the captures of 23 December. The mounts get a catalogue of their own because `resources/art/catalog.cvg.json` belongs to the package `villagers-by-trade`.

What the client knows: held item, visual effects (`Unsaddled`), position and velocity of every rider; who rides is decided as today (ADR-105, which says nothing about drawing), and the speeds (1.85, 2.0 and 2.15 times 180 units a second) stay in items.json. Mounts differ from one another only in picture and speed. Heights above the ground, speeds and distances such as `strideLength` are in world units; the hero is 35 units high and his hips lie about 11 above his feet; a cell is 1.5 world units, one art pixel at 900p and 1080p and two at 720p.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Rendering/World/Actors/MountRenderer.cs`: deleted
- `desktop/Carbon.Desktop.Rendering/World/Actors/MountPresenter.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Actors/RiderSeat.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Actors/MountRiding.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Actors/MountChange.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Actors/ActorFooting.cs`: comes with prompt 146
- `desktop/Carbon.Desktop.Rendering/World/Actors/LocalActorPresenter.cs`: comes with prompt 146
- `desktop/Carbon.Desktop.Rendering/World/Actors/RemoteActorPresenter.cs`: comes with prompt 146
- `desktop/Carbon.Desktop.VectorArt/CompiledMountArt.cs`: new
- `desktop/Carbon.Desktop.VectorArt/Compilation/MountArtCompiler.cs`: new
- `desktop/Carbon.Desktop.VectorArt/Dtos/Catalogs/CvgMountCatalogDto.cs`: new
- `desktop/Carbon.Desktop.VectorArt/Dtos/Catalogs/CvgMountEntryDto.cs`: new
- `resources/art/mounts/catalog.cvg.json`: new
- `resources/art/mounts/brown_horse.cvg.json`: new
- `resources/art/mounts/brown_horse_front.cvg.json`: new
- `resources/art/mounts/grey_wolf.cvg.json`: new
- `resources/art/mounts/grey_wolf_front.cvg.json`: new
- `resources/art/mounts/forest_stag.cvg.json`: new
- `resources/art/mounts/forest_stag_front.cvg.json`: new
- `tools/screenshots/Carbon.ScreenshotTool/ActorsLootFilmstrip.cs`: comes with prompt 146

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
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. In this round WorldSceneRenderer.cs belongs to the prompt `blow-and-fall` (185); others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

- A mount is art, not code: `resources/art/mounts/catalog.cvg.json` lists for each mount its item id, id, title, accent colour, file, front file, the seat point for south, side and north and the radius of its shadow; `VectorArtCatalogLoader` reads it beside the main catalogue for the game and for every mod, also for one without a main catalogue (where `ApplyOverlayDirectory` returns today), `MountArtCompiler` compiles it and `IVectorArtLibrary.TryGetMount(uint itemId, out CompiledMountArt?)` returns it. `MountRenderer` with its breed enum is deleted: `MountRiding` keeps the rule of who rides, `RiderSeat` the seat and the lift, and `MountPresenter` draws.
- Each animal has two rigs that share the clips of the first (`animationsFrom`): the main one is drawn before the rider, the front one after him, with neck, mane and head when seen from the side, chest, neck and head from the front, and rump and tail from behind, so that he sits between them with his near leg over the flank; both always show the same one of the three sides that `VectorRigRenderer` picks for the rider. `ActorFooting` reports a rider as grounded with the radius and height of the animal, so that `GroundPass` draws the contact and sun shadow of every figure, and the hero's own ring, without a change.
- The brown horse has a deep chest, an arched neck, a mane of five clumps, one white sock, a bridle and a saddle cloth #7F1D1D, and its back stays 22 units above the ground, where the saddle is today; its coat is #8B522D with one lighter and one darker value and a 1 px outline #0F172A.
- The grey wolf has the build and the size of `frost_wolf`, whose back is 21 units above the ground, with a ruff, paws, a bushy tail and a harness instead of bridle and saddle. The forest stag is slim with a pale throat; its outlined antlers belong to the main rig and so lie behind the rider, and seen from the front its head is five cells lower than today, so that nothing crosses the rider's face.
- The gallop, the clip `run`, has eight keys with a `strideLength` of 140 for the horse, 150 for the wolf and 160 for the stag, about 2.4 cycles a second instead of about 6. The hind pair lands at 0 and 0.12 of the cycle, the front pair at 0.30 and 0.42, each hoof stays down for about 0.1, from 0.55 to 0.85 the legs are gathered with the body 3 cells up, and the neck swings 6 degrees.
- Slow riding is the clip `walk` of 0.5 s with `strideLength` 70, so that `Locomote` changes to `run` above 182 units a second; a start sinks the body 2 cells for 120 ms, a stop braces the front legs for 180 ms, and each landing pair throws two dust cells. `ActorAnimationTracker.Gait` goes, and the clips run through `Locomote` and `Update` with a key derived from the rider's.
- A standing animal lives: a loop of 3.0 s with the barrel rising one cell, an ear flick of 160 ms every 4 to 7 s, a tail swing of 25 degrees in 500 ms every 5 to 9 s, a blink, and after 6 s horse and stag lower the head to graze while the wolf pants. The 6 s count from the moment `ActorAnimationTracker` switched to the clip `idle`, which it keeps already, and the other moments come from a hash of the rider's network id and the clock, so nothing new is stored.
- The rider gets two clips in `base_hero.cvg.json`, which the female body borrows, because a clip has no tracks per side and a leg is one bone without a knee: `ride` for the front and the back with the legs turned outwards around the barrel, and `ride_side` with both legs turned forward and lying on one another, so that only the near one shows, in the trousers and boots he wears. The fists lie at the rein, in `ride_side` the body leans 10 degrees forward and the existing `RunLean` adds 8 at the gallop, and he bounces one cell 40 ms after the animal; the painted leg and `RiderLegs` go.
- `MountChange` is a fixed table of eight transitions, begun only for a rider who was already on screen: mounting takes 220 ms, in which the animal fades in while it rises from 75 % of its height, the hero hops 6 cells (EaseOutCubic up, EaseInCubic down), the animal dips 2 cells and two puffs of dust rise. Dismounting takes 180 ms and runs the same way back.
- A thrown rider (`Unsaddled`) flies an arc 10 cells high in 300 ms and stays down for 200 ms in the pose of the clip `sit`, which his first step or action ends at once, while the animal rears for 250 ms and runs off 60 units, fading over 400 ms.
- With ReduceMotion mounting, dismounting and being thrown are a fade of 150 ms without hop, arc or run, a standing animal holds the first pose of its loop as `WorldActorRenderer.IdleTime` makes monsters and villagers do, and push and squash of a struck figure in `RemoteActorPresenter` stop too (flash and flinch stay). Nothing here flashes, and on Low the animal plays its clips as every figure does, without dust, ear, tail and grazing.
- `NameplateLayout` lifts the plate by the seat point of the mount instead of `MountRenderer.LiftOf`, so that name and marks sit over the rider's head for every mount, also a mod's.
- The budget is at most 26 shapes and 900 vertices for an animal from the side, both rigs together (about 420 vertices today, calculated), and at most 18,000 for 20 riders in view, with no new draw call and 0 bytes.
- `docs/mounts.md` and `docs/modding/README.md` with its Vietnamese copy say how a mod adds a mount (an item with `mountSpeed`, an entry in `mounts/catalog.cvg.json`, two rigs), and the four mount pictures of docs/screenshots are taken again; the guard `ResourceTests` and the audit `tools/audit/art_entries.py`, which know one catalogue and would call the new files orphans, read the second one too. `ActorsLootFilmstrip` gets a page mounts: three animals, three sides, standing, walk, eight keys of the gallop, mounting, thrown, solid black, with a row for Reduce Motion.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios at High and Low, and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/mounts-alive/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- mount_horse, mount_wolf, mount_stag and mount_other, before and after: English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high (the default under xvfb is Low), and mount_wolf once on Low.
- New scenarios: mount_stand (each animal standing, 11 h), mount_night (a horse at 22 h beside a campfire), mount_ride (CARBON_CAPTURE_FRAMES=12, frames 1/15 s apart, CARBON_AUTO_WALK=1,0: start and gallop).
- New film page mounts of tools/screenshots/filmstrip.sh in `ActorsLootFilmstrip`, as described in the last decision.

Tests:

- `TryGetMount` finds 440, 441 and 442, every item with `mountSpeed` has an entry, and a mod that brings only `mounts/catalog.cvg.json` adds a fourth and replaces the first.
- The validator refuses an entry without a seat, with a missing file, or with a front rig whose clips do not come from the main one, and `ResourceTests` refuses an art file that neither catalogue names.
- Animal and rider show the same side at every 5 degrees, and the hips are within 1 unit of the seat at 16 moments on 3 sides.
- From the side the rider's far leg lies inside the outline of his near one, and no shape of the front rig covers the near leg.
- At 1.85, 2.0 and 2.15 the gallop cycle takes 0.35 to 0.5 s, a hoof that is down moves less than 1 unit against the ground, and start and stop never jump more than 2 cells.
- A standing animal changes its picture within 5 s, and the same id, clock and standing time give the same picture.
- The three animals differ in solid black on each side, and no shape of the stag lies over the rider's head.
- `MountChange` never holds more than eight, starts nothing for a rider who comes into view mounted, ends the landing with the first step or action, and with ReduceMotion gives only alpha.
- With ReduceMotion a struck figure neither moves nor squashes and still flashes, and a standing animal keeps one pose.
- A rider has a contact and a sun shadow like every figure, with the size of the animal.
- At most 26 shapes and 900 vertices for an animal, and 20 riders for 600 frames allocate 0 bytes.
- Change on purpose: `ActorPlacementTests` 107 and 113 to 126, `MountRideTests` 235 to 250. Unchanged and green: the mount tests of engine and server.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): one effect, one class, named after what it shows. A class that only answers when and how strong (a pure function of time, seed and state) is apart from the one that draws. Split a large type into types with names of their own, not into more partial files.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- The server decides outcomes and timing. Draw from what the client already receives: no wire, server or balance change, and nothing on the screen that tells more than the server sent.
- No allocation per frame, no new package, no new project, no picture painted by hand, no new full-screen pass.
- `ReduceMotion` and `ReduceFlashes` are respected as docs/art/look.md rule 8 says. The Low preset draws static shapes only and costs no more than before.
- Decoration that needs chance takes it from a hash of place and time, never from the public world seed as gameplay uses it.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows how many lines of private copies went and which private copies stay, with the reason.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Hoof sounds: `WorldSoundDirector` belongs to `blow-and-fall`, and today a rider makes footsteps.
- Fighting from the saddle, passengers, and mounts without a rider in the world (ADR-105).
- Pets.
- Speeds and rules of riding.
