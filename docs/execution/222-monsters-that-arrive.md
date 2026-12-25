# 222 — Monsters that arrive, and a boss with an entrance

> **Type:** feat
> **Scope:** `engine`, `contracts`, `server`, `desktop`, `resources`
> **Depends on:** 183, 185, 211, 221
> **ADR:** ADR-134 (new, written in this prompt)
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/ActorVisualEffectMask.cs`
> - `engine/Carbon.AI/**`
> - `engine/Carbon.Creatures/Spawning/**`
> - `engine/Carbon.Creatures/Systems/BossLairSystem.cs`
> - `engine/Carbon.Maps/Rift/**`
> - `engine/Carbon.Maps/Tower/**`
> - `server/Carbon.Application/World/Arenas/**`
> - `server/Carbon.Application/World/Monsters/**`
> - `server/Carbon.Application/World/Treasure/TreasureService.cs`
> - `server/Carbon.Application/World/WorldBoss/WorldBossService.cs`
> - `server/Carbon.Application/World/Admin/WorldAdminCombatService.cs`
> - `server/Carbon.Application/World/Defence/BaseDefenceService.cs`
> - `server/Carbon.Application/World/Replication/AoiReplicator.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/**`
> - `desktop/Carbon.Desktop.Rendering/World/Bosses/**`
> - `desktop/Carbon.Desktop.Rendering/Camera/**`
> - `desktop/Carbon.Desktop.VectorArt/Animation/Poses/**`
> - `desktop/Carbon.Desktop.VectorArt/Compilation/**`
> - `desktop/Carbon.Desktop.Abstractions/World/**`
> - `desktop/Carbon.Desktop.Networking/Replication/**`
> - `desktop/Carbon.Desktop.Hud/Targeting/BossHealthBarWidget.cs`
> - `desktop/Carbon.Desktop.Audio/**`
> - `resources/art/monsters/**`
> - `tools/audit/art_entries.py`
> - `tools/screenshots/**`
> - `tests/**`
> - `docs/adr/**`
> - `docs/art/**`
> - `docs/screenshots/**`

## Context

Every monster comes into being the same way: `MonsterFactory.Spawn` makes it, the client fades it in for 0.25 s from 85 % of its size (`MonsterSpawnPose`). It may attack in the tick after its birth. In the open world nobody sees a birth, because `MonsterPlacer` puts it outside the view. These births are seen:

- the waves and bosses of rift and tower (`ArenaGrounds.SpawnMonster`),
- the minions a boss calls (`MonsterSpawnService`, a circle of 46 units around the caller),
- the guards of a treasure (`TreasureService.SpawnGuardLocked`),
- the world boss (`WorldBossService.RaiseWorldBossLocked`), announced ten minutes ahead with place and time, and then simply there,
- the boss of a lair when somebody waits for its return (`BossLairSystem`), and an administrator's `/summon`.

Seen in captures and read on 2cc58615:

- In the boss room of a rift the boss's bar stands at the top, and the boss itself is nowhere: spawn point 0 is the corner (2, 2) of a room of 20 × 20 tiles, the party stands at the south side (row 17). At the default zoom of 2.4 the window shows 4.7 tiles upward at 1280×720 and 5.9 at 1600×900. The first thing one sees of a boss is its back or its flank while it walks in.
- `RiftArenaLayout.GetSpawnTile` and `TowerArenaLayout.GetSpawnTile` hold the same rows twice.
- A boss roars at its first wound (`WorldSoundDirector`), never when it comes. At 70 % and 45 % of its health it changes its colours (`BossPhase`, `BossEnrage`) from one frame to the next; only the second change has a sound.
- Nothing on the ground shows where the announced world boss will rise.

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

**A state, not a trick of the picture (ADR-134)**

- `AiState.Arriving` with its class beside the others of prompt 211: the newcomer stands still, turns to its target and starts no attack until its tick; then it takes up the state it was born for. A blow or a call for help during the arrival gives it its target and does not cut the arrival short. It can be hit and can die.
- 0.6 s for an ordinary newcomer, 2.0 s for a boss, one rule in `Carbon.Creatures` in seconds. `MonsterFactory.Spawn` takes one value that describes a birth (`MonsterBirth` or a better name) instead of ten parameters; it says whether the birth is seen. The births listed above are; the spawner of the open world and the marchers of a base defence are not and stay as they are.
- Clients learn it from bit 11 of `ActorVisualEffectMask` (`Arriving`), set exactly as long as the state lasts, in the spawn and in the delta that ends it. No new packet and no new field.
- A client plays an arrival only for an actor whose first spawn carries the bit; everybody else keeps today's soft fade. If the bit ends before the picture has (somebody came late), the picture finishes within 0.1 s. A spawn that is sent again restarts nothing.

**Where a boss stands**

- One type holds the places of an arena of 20 tiles for rift and tower: entry, rows, and four places for a boss: (10, 12), (10, 7), (5, 10), (15, 10). A boss takes the first of them that is at least four tiles from everybody in the arena. The rows stay for all others.
- While a boss arrives within ten tiles, the camera leans up to 72 units toward it (in over 0.35 s, out over 0.5 s, own class beside `CameraRig2D`); the hero never comes nearer than two tiles to the edge. Not with Reduce Motion, not in a building.
- The bar of a boss comes in with its roar, not before.

**Four ways to arrive**

The art file of a species names one with the key `arrival`; a file without it or with an unknown word is refused with its name, for mods too. One class each behind one interface, a pure function of the seconds, the species and the ground; one class paints the squares, and it shares the square and the noise with the painter of deaths (185) instead of copying them.

- `rise`: out of the ground. A mound of 6 to 10 cells grows, breaks, and the figure pushes up from a fifth of its height with a small overshoot, clods fly. Clods have the colours of the tile it comes out of; on water they are drops and foam. For skeletons, golems, wardens, scorpions, worms, the Titan, the Rootwarden, the Pharaoh, everything that lives in water.
- `leap`: in from the side turned away from the nearest player, an arc of 44 units, landing with a squash and a dust ring. What flies comes down from above in a curve and does not land. For wolves, panthers, boars, hounds, gnolls, orcs, spiders, yeti, bats, moths, harpies, the Roc.
- `gather`: 14 to 20 cells of its body draw in along a spiral and become the figure, which fills in from below. For slimes, wraiths, djinn, gazers.
- `burn`: a ring of pixel flame opens, the figure stands in it as a dark shape and takes on its colours. For demons, salamanders, the Overlord.

A boss does the same larger: for 0.6 s the ground tells it (cracks in cells, pebbles that jump), then it comes, straightens up at 1.4 s with a thump (trauma 0.35, dust ring, the shadow opens to full size) and roars at 1.5 s (`combat_boss_roar`, once; the roar at the first wound is for a boss whose arrival nobody saw).

**The announced world boss**

Drawn from `WorldBossView` alone when its place is in view: from ten minutes a ring of broken cells in the ground, 3 tiles wide; from five minutes 5 tiles with embers, spores, sparks or frost in the colour of its species; in the last minute pebbles jump every two seconds; in the last ten seconds light comes from the cracks and the ground trembles (trauma 0.08 once a second within 12 tiles). The ring fades within 3 s after the boss has risen. A pure function of the time left.

**Phases**

When a boss falls under 70 % and under 45 %: it rears for 0.4 s (its `cast` clip where it has one, else squash and stretch), a ring of 16 cells in the colour of its rage runs out 60 units, trauma 0.25, and the roar or the rage cue. A boss first seen under those shares shows none of it.

**Reduce Motion, Reduce Flashes, Low**

- Reduce Motion: no hop, no lean, no trembling; the figure fades in over the same time inside the ring. Reduce Flashes: flames and cracks do not flicker. Low: the figure's motion and the ring on the ground, no flying cells.
- At most 120 cells per frame over all arrivals and phases, shared with nobody; 0 bytes per frame.

## Tasks

1. ADR-134 (accepted on the owner's delegation), then the state and the birth value, then the places, each with its tests and green.
2. Before the client work take the captures named below. Then the four ways, the boss, the omen, the phases, each commit green.
3. Take the captures again at High and Low and film strips for every way, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/monsters-that-arrive/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. The art documents and the modding guide name the key `arrival`.

Captures:

- New scenarios, before and after, as frame series at 0.2, 0.7, 1.1 and 1.6 s: the boss of a rift, a wave of the tower, minions of the Overlord and of the Pharaoh, guards of a treasure, a world boss rising; the omen at six minutes, forty seconds and five seconds, by day and at night; a boss passing 45 %. English and Vietnamese at 1280×720, English at 1600×900, with `GRAPHICS_QUALITY=high`.
- A film page: every species in the middle of its arrival, and the four ways in eight moments each with one species, also in solid black.

## Tests

- A newcomer whose birth is seen moves no unit and starts no attack before its tick, then walks at its target. A blow in between gives it the target and leaves the tick. It can die while it arrives, once, with its loot.
- The bit is set in the spawn and gone in the delta after the last tick; a birth nobody sees never carries it.
- With the default zoom at 1280×720 the head and feet of every arena boss are inside the window from every entry tile at the end of the lean. No boss is born within four tiles of a player while one of its places is free of them.
- The client: bit in the first spawn plays, no bit fades, a second spawn restarts nothing, the bit gone early ends the picture within 0.1 s.
- Every art file of a monster names a way; an unknown word and a missing key are refused with the file's name.
- The omen depends on the time left only; the ring is gone 3 s after the birth.
- A phase shows once, also when health goes up and down across 70 %; a boss first seen at 40 % shows none.
- With Reduce Motion the figure's place is the same in every frame; on Low no flying cell.
- Twelve arrivals and one boss allocate nothing per frame (`AllocationProbe`) and stay under the budget of cells.
- `ArenaBossTests`, `AiBehavior` tests, `WorldBoss` tests and the seeded tests of rift and tower stay green; where a golden value moves because monsters start 0.6 s later, say so in the pull request.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): the rule how long and where in the engine, the picture in the client. No partial file of a large type, no flag for bosses inside a class that could be told a size and a time.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- Damage, health, loot, counts and timers of rift and tower do not change.
- No allocation on the tick or per frame, no new package, no new project, no picture painted by hand.
- Decoration that needs chance takes it from a hash of actor and number, never from the public world seed.
- `WorldTickBenchmarks` at most 3 % slower.
- Zero warnings and no suppression.
- Not beside prompts 165, 168, 206 and 207, which move the same server files.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist, the one call in the scene renderer) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -n "GetSpawnTile" -- engine` shows one rule for both arenas.
- [ ] Frame figures before and after are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/ci/verify.sh --merge-master
```

## Out of scope

- How a room ends and the death of its last monster (prompt 221), deaths (185), the attacks and the brain of a monster (211, 215).
- Pets, companions and players.
- New music and new sound files.
