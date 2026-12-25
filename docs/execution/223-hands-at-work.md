# 223 — Hands at work: everybody sees what a player does

> **Type:** feat
> **Scope:** `contracts`, `server`, `desktop`, `resources`
> **Depends on:** 154, 164 part 2 (pull request 1); 185, 188 (pull request 2)
> **ADR:** ADR-135 (new, written in this prompt)
> **Pull requests:** two, one session each on its own branch. The first message of the session names the part.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Entities/**`
> - `server/Carbon.Abstractions/World/Sinks/ICombatEventSink.cs`
> - `server/Carbon.Application/World/Acts/**` (new)
> - `server/Carbon.Application/World/Actions/PlayerActionService.cs`
> - `server/Carbon.Application/World/Commands/WorldCommandExecutor.cs`
> - `server/Carbon.Application/World/Replication/**`
> - `server/Carbon.Host/Networking/**`
> - `desktop/Carbon.Desktop.Abstractions/World/**`
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/**`
> - `desktop/Carbon.Desktop.Rendering/Effects/**`
> - `desktop/Carbon.Desktop.Audio/**`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `desktop/Carbon.Desktop/Gameplay/**`
> - `resources/art/characters/**`
> - `resources/art/items/**`
> - `tools/screenshots/**`
> - `tests/**`
> - `docs/adr/**`
> - `docs/art/**`
> - `docs/screenshots/**`

## Context

Two friends play together. One fells a tree. The other sees a figure that stands still beside a tree that shakes. Read on 77d3d8a52:

- Others learn what a player does from `CombatHit` (a blow that landed on a body), `SkillCastBroadcast` (a shot or a cast) and the fishing view. A player who chops, mines, swings into the air, eats, drinks, builds, opens a door or a chest, tills, sows, waters, reaps, digs up a treasure, repairs or prays stands still for everybody else.
- For the player themself `ActionSession` starts a picture in three places: the primary action, a skill, and a click on a prop. Building from the palette, doors, chests, field work, digging, repairing and praying have none; a thing placed from the hand plays `chop` in 0.2 s.
- The blow of another player lasts `ActionDurations.Seconds` (an axe 0.30 s), the own one `HeroAttackTiming` (0.42 s).
- `WorldCommandExecutor.Execute` is the one place that knows the kind, the tile and the outcome of nearly every command of a player. Chests and furnaces run on queues of their own; the primary action is carried out by `PlayerActionService.Attack`.
- The hero has the clips idle, run, walk, attack, slash, cast, chop, mine, downed, swim, dive, jab, hook, slash_fore, slash_back, thrust, overhead, overhead_pick, bow_shot, staff_cast, sit, sleep, eat and one per skill. None is for a hand that works.
- Hammers, a hoe, a watering can, rods and seeds are items with a picture; there is no spade.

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

The owner's coordinator decided the following; do not ask, and do not widen it.

**Pull request 1: the act on the wire (ADR-135)**

- `PlayerAct` in `Carbon.Contracts.Entities`: `Swing`, `Eat`, `Drink`, `Reach` (door, gate, chest, furnace, station, switch), `Hammer` (build, repair, upgrade), `Fell` (take down), `Till`, `Sow`, `Pour`, `Pluck` (reap, pick up from the ground), `Dig`, `Kneel` (pray). One packet `PlayerActed` (S2C, `0x123F`): network id, act, item in the hand, and the aim as two floats like `SkillCastBroadcast`. It goes to those who know the player and not to the player. A lost one harms nothing; follow the channel rules of `carbon-network`.
- Server: one class (`PlayerActs` or a better name) is told player, act and place and puts it into the tick's outbound buffer: at most one per player and tick, and none while the same act of that player still runs. Which command is which act stands in one table that a test compares with `WorldCommandKind`: every command is an act or is named as none. The command executor tells it after a command succeeded, the two queues of chest and furnace after an opening succeeded, and `Attack` after a swing, a meal or a drink, also when the swing meets nothing. No feature service learns about pictures.
- Client: a player's swing starts with the act; `CombatHit` starts swings of pets only, and the number and the spark of the blow stay where they are. Own and other players take the length of every act from one rule; `ActionDurations` and `HeroAttackTiming` do not disagree any more.
- The own act begins at the click, before the server answers, wherever the client sends one of these commands; one class decides which act that is. Refused before it was sent, it does not begin.
- Until pull request 2 the acts without a clip of their own use the nearest existing one.

**Pull request 2: the pictures**

- One clip per act in the art of the hero, for three views, for both bodies. Each has a readable key pose, a moment of contact and a way back:
  - `reach` 0.30 s: a step of the arm forward, the hand on the leaf or lid at 0.12 s. Two hands for a chest.
  - `hammer` 0.42 s: up, down, contact at 0.18 s; two quick strokes when repairing.
  - `fell` 0.48 s: both hands, from the side.
  - `till` 0.55 s: the hoe swings over the shoulder and pulls back; contact at 0.25 s.
  - `sow` 0.45 s: the hand goes to the belt and casts in a half circle.
  - `pour` 0.80 s: the can tilts, water falls for 0.45 s.
  - `pluck` 0.40 s: bend, take, the thing goes to the bag.
  - `dig` 0.70 s, repeats while the digging lasts: spade down with the foot, throw aside.
  - `kneel` 1.2 s: down on one knee, head bowed, up again.
  - `drink` 0.60 s: head back; `eat` stays.
- The tool of the act is in the hand while it lasts: the hammer the bag holds when one builds from the palette, the hoe, the can, a hand of seeds, a spade that exists only as a picture (own art entry, no item). Afterwards the item of the hotbar is back.
- At the moment of contact, not at the click: chips or clods in the colours of what is hit (`PropChipColors`, the tile's colour), water in drops, seeds as single cells, a splinter of light under the hammer, and the sound that exists for it today. For others the sound is placed in the world and quieter, as with swings.
- Legs and arms part: walking during `reach`, `sow`, `pluck`, `eat` and `drink` keeps the legs walking and the arms at work. The other acts end when one walks away, within 0.08 s.
- In a boat, on a mount and in water only `eat`, `drink` and `reach` are shown.
- Reduce Motion: the arms move, no leaning body and no flying cells. Low quality: no flying cells.
- No allocation per frame; at most 40 cells per act.

## Tasks

1. The ADR first (accepted on the owner's delegation), then contracts, server, client of pull request 1, each step green.
2. Measure with the load bots (50 bots, 300 s) what the acts add to sent bytes per client and to the tick, before and after, and write it into the pull request.
3. Pull request 2: captures before, the clips one after another with film strips, the tools, the contacts, captures after at High and Low. Look at every film with the Read tool, also in solid black, and improve until they are beautiful, not only correct.
4. Put pairs that show the result under `docs/screenshots/hands-at-work/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request. `docs/art/combat-animation.md` gets a section for the acts.

Captures (pull request 2):

- New scenarios: two players at a field (one tills, one waters), one builds a wall from the palette while the other opens the door, one fells a tree while the other mines, one digs up a treasure, one prays at a shrine. Frame series at 0.05, 0.15, 0.25 and 0.40 s. English and Vietnamese at 1280×720, English at 1600×900, with `GRAPHICS_QUALITY=high`.
- A film page of every clip in eight moments for three views and both bodies.

## Tests

- Every `WorldCommandKind` is in the table; a refused command tells no act; a repeated one tells none while the first runs; a mass building of 60 tiles tells one.
- A swing into the air, a stroke at a tree, a meal and a drink are told; a blow on a monster is told once, not again by its hit.
- Those who do not know the player get nothing, the player gets none of their own.
- Round trip of the packet; a live test with two real clients: one fells a tree, the other sees `Swing` (`LiveOpcodeAllowlist.txt` does not grow).
- The length of an act is the same for the own hero and for another player, for every weapon and tool.
- Pull request 2: every act has a clip with a contact mark in both bodies; the cells and the sound start at the contact; walking away ends the act within 0.08 s; Reduce Motion draws no cells; twelve players at work allocate nothing per frame.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No forwarding member, no fallback and no setting for an older version; what the act replaces goes (`SwingRules` for players, the numbers of `ActionDurations` that nobody needs).
- The act is a picture. It grants nothing, blocks nothing and is never read by a rule.
- The server tells what happened, the client draws it; nothing the owner of a chest would hide (its content, its rights) is in the packet.
- No allocation on the tick or per frame, no new package, no new project, no picture painted by hand.
- Zero warnings and no suppression.
- Pull request 1 not beside prompts 165, 168 and 171.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (the queues of chest and furnace, a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] `git grep -n "StartsSwing" -- desktop` shows pets only.
- [ ] Figures of the bots (pull request 1) and of the frame (pull request 2) before and after are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Villagers (186), monsters (185, 222), pets.
- New tools as items, new sounds.
- Whether another player may see into a chest.
