# 185 — What is struck gives way: pushed monsters, real deaths, falling trees and breaking rock

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 136, 138, 141, 144, 146, 147, 148, 149, 150, 155, 157, 173, 183, 193, 194
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.Collection.cs`
> - `desktop/Carbon.Desktop.Rendering/World/LootDropTracker.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/WorldActorRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/DyingMonsterPresenter.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/FallenPose.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Props/FallingProps.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Props/FallingProp.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Props/PropFallPose.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Props/PropStrikeMotion.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/ContactQueue.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/PropImpactPresenter.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/PropChipColors.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/ImpactPresenter.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/CombatFeedbackTracker.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/PropHitState.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/DebrisParticleEmitter.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/ImpactStains.cs`
> - `desktop/Carbon.Desktop.Rendering/Feedback/ImpactMaterialColors.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/JumpDustVfx.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/VfxPresentation.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/ActionVfxRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/Skills/CastFrame.cs`
> - `desktop/Carbon.Desktop.Rendering/Atmospherics/ShoreFoamRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Overlays/LootLabelRenderer.cs`
> - `desktop/Carbon.Desktop.Rendering/Overlays/WorldEntityOverlayRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/Animation/Poses/MonsterDeathPose.cs`
> - `desktop/Carbon.Desktop.VectorArt/Animation/Poses/MonsterDeathTimeline.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorPropRenderer.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/DyingMonsterView.cs`
> - `desktop/Carbon.Desktop.Abstractions/Events/PropImpactEvent.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/DyingMonsterBuffer.cs`
> - `desktop/Carbon.Desktop.Networking/World/MapMutationApplier.cs`
> - `desktop/Carbon.Desktop.Audio/WorldSoundDirector.cs`
> - `desktop/Carbon.Desktop.Audio/WorldSoundCues.cs`
> - `docs/audio.md`
> - `tools/screenshots/Carbon.ScreenshotTool/AnimationStateFilmstrip.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/HeroImpactFilmstrip.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/BossShowcaseSheet.cs`
> - `tests/desktop/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `tools/screenshots/**`

## Context

Nothing that is struck gives way today. Read on commit 3413f824 (master with the approved branches of that hour) and on the heads of prompts 146 and 148 (148 is on master now); line numbers are from 3413f824.

Monsters: in the film page `hero_impact` a slime turns white and never moves, because `RemoteEntitySession.OnCombatHit` (500) starts the hit timer only for blows of others. In the page `anim_death` it is white for 80 ms, hardly changes until about 310 ms and then shrinks while it fades; every rank, bosses too, takes 550 ms (`DyingMonsterView` 14, `MonsterDeathPose` 37 to 42) and starts from the idle pose. A dying monster loses its shadow, its depth in water, its jump height, its gear and its light, and one that the hero kills starts to die when the packet arrives, up to 120 ms before the blade is there.

Props: a felled oak is a stump in the next frame, with 22 chips in fixed colours and the logs already at the middle of the tile. A struck tree shakes on a sine of 68 rad/s (`WorldSceneRenderer.Collection` 81 to 87), the crown leans by tile parity (101) and the trunk by another rule (`VectorPropRenderer` 72), the notch is a triangle and the cracks are thin lines (293, 320). Dust and stains are smooth discs (`JumpDustVfx` 157, `ImpactStains`), and a monster that dies in water raises beige dust (`DyingMonsterPresenter` 53).

Faults to fix on the way: chips, sound and number of a tool blow come with the packet and not with the tool (docs/art/combat-animation.md 3.4 asks for contact); `CombatFeedbackTracker.IsLocalStrike` (374) takes a neighbour's blow for the hero's own while the hero swings; the last blow on a prop is shown as critical (`MapMutationApplier` 158); stone and metal walls throw green or tan chips and sound like wood (`WorldSoundCues` 102); the boss death cue never plays, because `WorldSoundDirector` forgets the boss (540) before the blow is presented (169) (read, not reproduced); the white of a dying monster ignores ReduceFlashes; a full dust array overwrites slot 0; a drop lies under a monster that still stands; ReduceMotion does not reach `RoofRenderer` (75, never set), `ShoreFoamRenderer` (32) and `VfxPresentation` (14); no capture shows felling or mining.

Work in this order, one push each, all but the last with [skip ci]: contact queue and own pushes, deaths, props, ReduceMotion and captures. Prompts 183 (doors and furnace in `WorldSoundDirector`, meshes in `MapMutationApplier`), 193 (the clock of the shrines in `WorldSceneRenderer`) and 194 (music and loops in Carbon.Desktop.Audio) change files of this package, all three also docs/audio.md, so it comes after them. Until prompt 181 gives the client the true maximum of a prop, one whose chunk arrives half broken counts as whole, and its lean and its notch start from there. `WorldEffectsPass`, `Atmosphere`, `LightningRenderer`, the two actor presenters, `ActorFooting` and `VectorRigRenderer` belong to other packages, so the signature of `CombatFeedbackTracker.DrawDebrisParticles` stays.

Units: a cell is 1.5 world units, drawn as `WildPixels.Length(1.5f, WildPixels.Of(batch))` (one art pixel at 900p and 1080p, two at 720p); `Carbon.Desktop.VectorArt` does not see `WildPixels` and works in world units; a tile is 32 units; alpha is 0 to 255; trauma is the strength of the camera shake from 0 to 1 (`TraumaShake`, the offset grows with its square).

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `desktop/Carbon.Desktop.Rendering/World/LootDropTracker.cs`: comes with prompt 146
- `desktop/Carbon.Desktop.Rendering/World/Actors/FallenPose.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Props/FallingProps.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Props/FallingProp.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Props/PropFallPose.cs`: new
- `desktop/Carbon.Desktop.Rendering/World/Props/PropStrikeMotion.cs`: new
- `desktop/Carbon.Desktop.Rendering/Feedback/ContactQueue.cs`: new
- `desktop/Carbon.Desktop.Rendering/Feedback/PropImpactPresenter.cs`: new
- `desktop/Carbon.Desktop.Rendering/Feedback/PropChipColors.cs`: new
- `desktop/Carbon.Desktop.VectorArt/Animation/Poses/MonsterDeathTimeline.cs`: new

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

- `ContactQueue<T>` is a fixed ring of eight waiting blows with the rule of `ImpactPresenter.SecondsUntilContact` (at most 120 ms until the swing reaches its contact picture); it is taken out of `ImpactPresenter`, which uses it for its strikes. A monster that the hero kills with a melee swing stays standing in its last pose until its blow is presented, and only then does its death clock start (on the drawing side: `DyingMonsterPresenter` subtracts the wait, the network code is told nothing); kills by others, shots and effects start at once.
- `PropImpactPresenter` takes the prop part out of `CombatFeedbackTracker` (draining the events, `PropHitState`, chips, sound): the hero's own blow is the first change of a prop in a running swing that lies inside `ToolReach` and within 60 degrees of the aim, and it waits in a `ContactQueue` like a strike, while blows of others are shown when they arrive. Lean, flash, chips, number and sound of the hero's blow then start in the same frame, and the swing holds for 40 ms, 70 ms on the last blow, with the hit-stop that `ImpactPresenter` owns.
- A monster the hero hits gives way: in the sorted pass `WorldSceneRenderer` hands `remote with { HitFlashRemaining = ... }`, counted from the presented hit, to the actor renderer, so that the existing push of `MonsterHurtPose` runs: 4 units backwards at 40 ms and home by 180 ms (EaseOutCubic), 40 % of that for a boss, and only the flinch of the bones while it attacks. With ReduceMotion no copy is made and only the flash stays.
- `DyingMonsterView` gives the length of a death by rank (an ordinary one 900 ms instead of 550) and `MonsterDeathTimeline` the moments inside it: until 50 ms white in the struck pose, moved 3 units along the blow; until 230 falling, opaque, on `KeyframeEase.In` (the curve of `UiMotion.EaseInCubic`, which the VectorArt project cannot reference); at 230 it lands with dust and springs up 1.5 units until 330; until 700 it lies still with its lights out; until 900 it leaves in four steps of alpha. `FallenPose` works out once, when the death starts, which clip and time the monster was caught in (attack phase, stride or idle), so that it falls from what it was doing.
- The four styles end as a body and not as a shrinking picture: collapse sinks to 35 % height, topple tilts to 80 degrees, splat is 1.6 wide and 0.3 high by 120 ms and stays so, dissolve leaves in four steps of alpha over 500 ms. When the body goes, 10 to 14 squares of 2 cells in the colours of its `impactMaterial` rise from it; Low keeps today's 550 ms without squares, and ReduceMotion drops the push and the bounce.
- An elite takes 1,200 ms and a boss 2,600 ms: the boss is white until 120, staggers until 900 with a tremble of 1 cell and bursts of 10 cells at 200, 420 and 640, topples until 1,250, lands with 16 dust cells and trauma 0.6 within 400 units (only while Screen Shake is on), lies until 2,000 while its light fades in 500 ms, and crumbles into 24 cells; on Low it takes 1,400 ms. `DyingMonsterBuffer` keeps each entry for its own length plus the 0.12 s it may have to wait and, when full, drops the oldest of the lowest rank.
- A dying monster keeps what it stood in: foot point, depth in water, jump height, contact shadow, gear, rank look and light come from `ActorFooting.Remote` and the snapshot, its white goes through `ImpactFeelOptions.ScaleFlash`, and over water the landing throws spray instead of dust. `LootDropTracker.NoteDeath` gets the time of the landing and holds marks, item and label (`LootLabelRenderer`) of a drop within 48 units until then, while picking it up works at once; the hub therefore collects the dying and the falling first, then calls `Observe`, then collects the figures and leaves out the drops that are still held.
- A felled tree falls: `FallingProps` is a table of eight, filled from the prop as it was before the blow (`PropImpactEvent.Previous`) and drawn at 15 pictures a second over the stump. Until 133 ms it cracks and leans 5 degrees, until 600 it topples to 88 degrees in seven steps with one leaf cell each, at 600 comes the thud (12 dust and 10 leaf cells, the cue `harvest_break`, trauma 0.18 within 192 units), it lies for 133 ms and leaves in two alpha steps by 867; its logs start their arc at the thud.
- It falls to the left or the right, away from the hero; when struck from the north or the south, or by somebody else, to the side without a wall within two tiles, else by the prop's own hash. Trunk and crown turn about the foot as one entry of the sorted pass (`GroundItemKind.FallingProp`); a young tree takes 400 ms, bush, cactus and mushroom are pressed to 40 % height in 80 ms with 8 cells, and nothing falls when a chunk loads.
- `PropStrikeMotion` replaces the sine shake: the trunk moves 2 cells away from the blow in 30 ms and is back by 150 ms with 1 cell of overshoot (EaseOutBack), the crown 1 cell more and 30 ms later with 3 to 5 leaf cells, rock moves 1 cell for 60 ms, a bush is 90 % high for 120 ms. One rule of lean replaces the two of today, (1 - health) x 6 degrees to the side of the prop's own hash, for trunk and crown about the same foot; the flash stays 72 %, times 0.35 with ReduceFlashes, and walls only throw chips and sound.
- Damage is drawn in pixels: the axe notch and the cracks are tables of whole cells for 75, 50 and 25 % health, and ore cells shine for 80 ms when struck (steady with ReduceFlashes). After the last blow a rock stands for 66 ms, then the rubble appears and 5 to 7 outlined chunks in its colours hop 8 to 12 units, land by 260 ms, bounce 3 units, lie for 400 ms and leave in two alpha steps, with 8 dust cells.
- `PropChipColors` takes the three largest fills of a prop's art, once per kind, so that chips have the colours of the thing that is struck; chips get a ground line, one bounce, 250 ms of rest and two alpha steps. `JumpDustVfx` draws square cells (#C8B894 and #8F7F62, on water #BFD4E6) and replaces its oldest puff when full, and `ImpactStains` are flat stepped patches of 9 to 26 units after the monster's radius, without a gradient.
- `PropImpactEvent` carries `Previous` and the structure kind (of a demolished wall it is known only before the change), and `MapMutationApplier` no longer writes a number for a prop blow nor marks the last one critical: the presenter adds it from `DamageDealt` at contact through `CombatTextFeed`. `WorldSoundCues` lets struck stone and metal walls sound like rock (`HarvestMine`) and wood like wood (`HarvestChop`), which docs/audio.md then says, and `WorldSoundDirector` remembers the last boss for 3 s, so that `combat_boss_death` is heard at last; there is no new sound file.
- The setter of `WorldSceneRenderer.Feel` hands ReduceMotion on to `RoofRenderer` (also when it is created again), to `VfxPresentation` (a field that `CastFrame.At` reads instead of a static that is always false) and to the shore foam through its `still` argument; the two lines for `Atmosphere` and for `LightningRenderer` in `DrawLightning` are written by whichever of this package and `fire-and-weather` is merged second. With ReduceMotion nothing falls, hops, trembles or is pushed, and a body or a tree stays where it was struck and fades in the last 200 ms of its time, while on Low the stump and the drops appear as today without a falling prop, chunk or cell; the budget is 160 cells, 8 falling props and 2,600 vertices more than with the same trees standing (eight stumps of 235 and 160 cells of 4, calculated), none when nothing is struck, and 0 bytes.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios at High and Low, and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/blow-and-fall/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- combat_sword, monsters_near, tree_stages, wood_tools, boss_lair, rift_boss, plates_fight and loot_row, before and after: English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high, and combat_sword once more on Low.
- New scenarios with a frame series (CARBON_CAPTURE_FRAMES=40, frames 1/15 s apart, CARBON_AUTO_ATTACK=0.55, which swings hotbar slot 1 due east): chop_tree (a grown tree on the tile east of the hero, axe) and mine_rock (an ore rock there, pickaxe); choose prop and tool so that the last blow falls inside the series: blow, crack, fall, thud, logs.
- Film pages of tools/screenshots/filmstrip.sh: anim_hurt; hero_impact at 0, 40, 90 and 180 ms; anim_death at 0, 50, 140, 230, 330, 700 and 860 ms per style and at 0, 120, 420, 900, 1250, 1700 and 2300 ms for a boss; bosses_showcase; new page anim_fall in `AnimationStateFilmstrip` (tree, young tree, bush and rock from the last blow to the end); each with a row for Reduce Motion and one for Low.

Tests:

- `ContactQueue` never holds more than eight, the one due soonest gives way, the wait is at most 120 ms and 0 for others' blows, shots and effects; a monster killed by the hero's swing stands until then and its death starts at 0.
- A neighbour's blow on the next tile during the hero's swing is not the hero's; of two changes in one swing only the first in reach and within 60 degrees is.
- The push is 4 units at 40 ms, home at 180, 1.6 for a boss, none with ReduceMotion but a flash, only bones while attacking.
- The pose per rank and style at the listed times is opaque until 700 ms, no entry leaves the buffer before its length, and with 33 deaths the boss stays.
- A death in water keeps its wade depth, in the air its height, and its white is 35 % with ReduceFlashes.
- A tree falls away from the hero for 8 directions, not onto a wall within two tiles while the other side is free, never on a chunk load, and always to the same side for the same prop.
- Loot and logs are held until the landing and can be picked up before.
- Every prop kind gives three chip colours, struck stone and metal walls sound like rock and wood like wood, and the boss death cue plays once.
- 32 deaths, 8 falls and 64 chips stay in the budget and 600 frames allocate 0 bytes.
- Change on purpose: `MonsterDeathPresentationTests`, `MonsterDeathStyleTests` 23 and 61, `AudioSettingsAndDirectorTests` 290 to 309 (it leaves out the frame in which the boss is already gone, so it cannot see the silent cue) and 460, the numbers in `MapMutationApplierTests`, `PixelEffectTests` 102, 137 and 153. Unchanged and green: `ImpactFeelTests` 217 to 227, `ItemBreakFeedbackTests`, `BiomeAndHitRendererTests`.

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

- Cracks and health on walls and doors: the client gets no health of a structure.
- New sounds, the hero's own fall, entrances, phases and omens of bosses.
- The art of monsters and props (150, 142), plates and number styles (148), roofs, doors and furnace sounds (183).
- ReduceMotion for blows of others, which `RemoteActorPresenter` draws (package `mounts-alive`).
