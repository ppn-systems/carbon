# 186 — Villagers who look like their trade and turn to you

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** 140, 141, 144, 146, 148, 150, 155, 158, 173, 193
> **ADR:** none
> **Declared paths:**
> - `resources/art/npcs/village_merchant.cvg.json`
> - `resources/art/npcs/general_trader.cvg.json`
> - `resources/art/npcs/wandering_trader.cvg.json`
> - `resources/art/npcs/ore_broker.cvg.json`
> - `resources/art/npcs/provisioner.cvg.json`
> - `resources/art/npcs/scroll_merchant.cvg.json`
> - `resources/art/npcs/shrine_keeper.cvg.json`
> - `resources/art/npcs/tower_keeper.cvg.json`
> - `resources/art/npcs/rift_keeper.cvg.json`
> - `resources/art/npcs/festival_keeper.cvg.json`
> - `resources/art/npcs/harbour_master.cvg.json`
> - `resources/art/catalog.cvg.json`
> - `resources/art/README.md`
> - `resources/config/festival.json`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgEntityRigDto.cs`
> - `desktop/Carbon.Desktop.VectorArt/Dtos/CvgRigLookDto.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/CvgBlueprintCompiler.cs`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/RigLookCompiler.cs`
> - `desktop/Carbon.Desktop.VectorArt/Animation/CompiledVectorRig.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorRigRenderer.cs`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/RigShapePainter.cs`
> - `desktop/Carbon.Desktop.Rendering/Water/CreatureLights.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/RemoteEntityState.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/RemoteEntitySession.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/VillagerGaze.cs`
> - `tests/architecture/Carbon.Architecture.Tests/LocalizationStore.cs`
> - `tools/screenshots/Carbon.ScreenshotTool/VillagerSheet.cs`
> - `tests/desktop/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `tools/screenshots/**`

## Context

Read on commit 3413f824 (master with the approved branches of that hour, prompt 150 among them), on the heads of prompts 144, 146 and 155 (155 is on master now), and in their pictures; line numbers are from 3413f824. Prompt 150, which is on master, redrew five villagers (auctioneer, elder, fortune teller, master blacksmith, village guard); the other nine that a player meets at every stall, shrine and tower are still copies of one figure.

Shapes 35 to 49 of each file paint eyes, cheeks and brows smaller than an art pixel, which read as goggles or a black bar (`village_snow.jpg`, `village_desert.jpg` under docs/screenshots/village-and-ledges); nobody blinks, and the idle clip moves less than an art pixel, so a villager is a still picture (with ReduceMotion on purpose: since prompt 150 `WorldActorRenderer.IdleTime` holds the idle clip of villagers and monsters on its first pose). In solid black village merchant, general trader and wandering trader are one shape, and so are scroll merchant, shrine keeper, tower keeper and rift keeper: only colour tells them apart, which rule 6 of docs/art/look.md forbids. In `village_swamp.jpg` the merchant shows the customer, who stands four tiles away with the offer to trade on screen, his back, because a standing villager keeps the direction of the last step (`RemoteEntityState.FacingDir`), and in `village_night.jpg` he is nearly black. The walk clip has no `strideLength`, so feet slide.

A villager costs 1,046 to 1,102 vertices from the front, about 210 of them for the painted face, while the hero's whole face of prompt 144 costs 32 (calculated).

Faults to fix on the way: the festival keeper (archetype 216) has no art and is drawn as the guard (`VectorArtLibrary` 110; seen in docs/screenshots/creatures-redraw/spawn-dusk.jpg), while harbour_master (202) has art, a catalog entry and an exception in a test but no villager uses it; in all five festivals a decoration stands on the Elder's tile (same picture, top right); a `ring` shape ignores its second radius (`RigShapePainter` 241 to 247); shape 0 is a second shadow under the one every figure gets; the clips attack, slash, cast, chop and mine of these files are never played; the lines of resources/art/README.md that give ids and counts still describe an early version (npcs 201..204, monsters 101..107, items 1..32).

The package changes pictures and which way a standing villager looks; trade, quests and movement stay with the server. Sizes such as 5x6 are cells of 1.5 design units of these art files, about one art pixel at 1600x900 (a villager is 34 design units or 23 cells high, its body 9 cells wide).

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `resources/art/npcs/festival_keeper.cvg.json`: new
- `resources/art/npcs/harbour_master.cvg.json`: deleted
- `desktop/Carbon.Desktop.VectorArt/Dtos/CvgRigLookDto.cs`: new
- `desktop/Carbon.Desktop.VectorArt/Compilation/RigLookCompiler.cs`: new
- `desktop/Carbon.Desktop.Networking/Replication/VillagerGaze.cs`: new
- `tools/screenshots/Carbon.ScreenshotTool/VillagerSheet.cs`: new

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

- An art file of a person may carry a `look` block (skin, skinShadow, hair, hairHighlight and iris as #RRGGBB, `hairPart` and `eyeStyle` as the indices of the race options, `hairLine` in design units): `CvgRigLookDto`, compiled by `RigLookCompiler` into `CompiledVectorRig.Look`. `VectorRigRenderer` then draws the face and hair of prompt 144 in the colours of that look, with the blink every 2.4 to 5.5 s, as it does for the hero, but poses no arms and no held item; the portrait in the target frame goes through the same method and gets the face with it.
- The order on such a rig is body, face, hair cut at `hairLine`, and last the shapes on the `headgear` bone, so that hat, moustache, spectacles and mask lie over the face. The painted eyes, cheeks, brows and hair (shapes 35 to 52 of `village_merchant.cvg.json` and their copies), the root ellipse that doubles the ground shadow (shape 0) and the unused clips attack, slash, cast, chop and mine leave the files; from the front a villager draws at most 40 shapes and 1,000 vertices, with three values per material and a 1 px outline #0F172A.
- Each trade has its own outline in solid black: the village merchant has a belly 12 cells wide where the others have 9, a cream apron, a moustache and a felt hat with a feather of 2x5; the general trader is 7 wide, with a waistcoat, a ledger of 5x6 and a pencil; the wandering trader carries a pack of 14x16 on the back that reaches from the hip to above the shoulders, with a blanket roll and a pot that swings on the tail spring, a staff and a straw hat; the ore broker is stocky, with a helmet lamp of 2x2, a pick on the back and hand scales.
- The provisioner has a headscarf, an apron and a basket of 7x5; the scroll merchant a robe to the floor, two crossed scroll tubes and spectacles; the shrine keeper a pointed hood, a stole and a censer; the tower keeper half a suit of plate and a key ring of 5x5; the rift keeper a closed mask and three shards of 2x3 that circle in 4 s. The festival keeper (archetype 216, new file) wears a two-tipped cap with bells and motley in #BC4C52 and #E0CA98.
- The breath lifts body and arms by 1.6 design units, at least one art pixel at the default zoom up to 1080p (keys at 0, 0.45, 0.55 and 1.0 of a cycle of 2.4 to 3.2 s), the head follows 120 ms later, the feet stay, and once in a loop the weight moves one cell to the side in 1.2 s.
- `RemoteActorPresenter` plays only `idle` and `walk`, so the work is part of one `idle` loop of 9 to 14 s with rests of 3 to 8 s: the merchant tosses an apple 8 cells high (1.4 s), the general trader writes (2.4 s), the ore broker weighs with scales tilting 8 degrees (2.2 s), the provisioner sorts loaves (2.0 s), the scroll merchant turns a page (3.6 s), the shrine keeper swings the censer 20 degrees (2.4 s), the tower keeper turns the keys (0.5 s). Tools sit on the `tail` and `aura` bones; with ReduceMotion the game holds an idle clip on its first pose (`WorldActorRenderer.IdleTime`), so the first key of every loop shows the villager with the tool in hand, while walking and the Low preset play on.
- Walking becomes a stroll: 0.95 s with `strideLength` 40 and eight keys, legs 18 degrees, arms 9, a foot lift and a body bob of one cell, held once by `village_merchant` and borrowed by the others through `animationsFrom`. `CvgBlueprintCompiler.ResolveAnimations`, which refuses a file with both fields today, lets a file have clips of its own besides the borrowed ones, and its own clip wins; the bodies of a race go on declaring none, as docs/art/character-bodies.md says.
- `VillagerGaze` turns a standing villager to the player: within the 175 units at which the game offers to talk (`StationReach.NpcPx`) it faces them after 80 to 200 ms (a hash of the network id), once they have been more than 32 units beyond it for 1.6 s it looks south again, and it never turns while walking. It is stepped in `RemoteEntitySession.AdvanceLocked` for `EntityKind.Npc` and used in `BuildRemoteView`, needs nothing from the server, and because a turn is one change of picture it needs no other form for ReduceMotion or Low.
- Every villager carries a lamp of 3x5 cells at the belt, #FF9A3C with a core #FFF1C2, as part of the figure at all hours; its light of 64/0.45 (radius/strength) in #FFC440 comes from the `lights` of the art file and fades in with the dark like every lamp. `CreatureLights` collects it for `EntityKind.Npc` too (`TryGetNpc`), inside its limit of 24 lights, steady with ReduceFlashes and on Low.
- `RigShapePainter` draws a `ring` shape with rx and ry; today it takes only the first (`s.P1.X`), which turns the flat halo of 11.2x3.6 of scroll merchant, shrine keeper, tower keeper and rift keeper into a circle around their legs.
- `harbour_master` goes: the art, its catalog entry 202, its exception in `LocalizationStore` (lines 218 to 230) and `harbour_master.kind` in both ini files; entry 216 `festival_keeper` comes in, so the count stays 15. Every id of npcs.json has a rig and every rig an id, which a test reads from the files, so that nobody is drawn as the guard by default any more.
- In `resources/config/festival.json` the two upper decorations of all five festivals move from (3,-3) and (-3,-3) to (3,-5) and (-3,-5): bare paving where no person, structure or prop stands. Today the right one stands on the Elder's tile.
- `VillagerSheet` in the screenshot tool, registered with one line in `ArtShowcaseRunner`, draws every villager from the front, the side and the back, the idle loop at six times, and all of them in solid black in one row. Look at the page: a trade that cannot be named in black is drawn again.
- The budget is 1,000 vertices for a villager from the front (1,046 to 1,102 today) and at most 60,000 for 60 villagers in view, with no more draw calls than today on the reference scene and 0 bytes in 600 frames.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios at High and Low, and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/villagers-by-trade/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- village_temperate, village_desert, village_snow, village_swamp, village_night, trade_merchant, trade_desert, target_villager, season_christmas and hud_village, before and after: English and Vietnamese at 1280x720, English at 1600x900, with GRAPHICS_QUALITY=high (the default under xvfb is Low), and village_temperate once on Low.
- New scenarios: hub_people (the square of Skyhaven with the keepers in view, 11 h), stall_night (a village stall at 22 h with the hero beside it), villager_turns (CARBON_CAPTURE_FRAMES=8 with CARBON_AUTO_WALK past a merchant: he turns to the hero and back).
- New film page villagers of tools/screenshots/filmstrip.sh (`VillagerSheet`): the turn-around, the idle loop, the stroll and the row in solid black.

Tests:

- Every id in npcs.json has a rig of its own and every npc entry is used; 216 is not the guard.
- No two villagers have the same front outline in one bit.
- A rig with a look draws face and hair, blinks, and draws headgear after the hair; a rig without one draws exactly today's vertices.
- At most 40 shapes and 1,000 vertices from the front, no root shadow, only idle and walk.
- The idle picture changes at least every 8 s, the feet never move, the breath is 1.6 design units, and the pose at time 0, the only one with ReduceMotion, has the tool in hand.
- `VillagerGaze` turns after 80 to 200 ms inside `StationReach.NpcPx`, does not flip in the 32 units beyond it, looks south after 1.6 s outside and never changes while walking.
- `animationsFrom` with own clips: the own one wins; a chain and a missing file still fail.
- A ring with rx 11 and ry 4 has those bounds.
- No decoration of any festival stands on the tile of a person, structure or prop of Skyhaven.
- 600 frames with 60 villagers at night allocate 0 bytes and add at most 24 creature lights.
- Change on purpose: `BodyRigParityTests` 121 to 132 (the case "both"), the text of `VectorArtCatalogTests` 43 (the count stays 15). Unchanged and green: `RigPartTests`, `CreatureRedrawTests` and the hero's sheets.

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

- The five villagers of prompt 150 keep their files; a `look` block for them is a small edit later.
- Waving, a glance before a talk, festival hats and a quest mark.
- Where villagers stand and walk, opening hours and residents: the server and the owner decide.
- Pets and monsters.
