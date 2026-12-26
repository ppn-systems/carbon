# 317 — Names over the heads

> **Type:** feat
> **Scope:** desktop, resources (one text)
> **Depends on:** 169, 285, 294, 305, 316 (its first and second part divide the classes that draw the plates; 305 changes how an outlined letter is drawn; the other three edit callers and the construction sites)
> **ADR:** none (docs/art/look.md, ADR-068, ADR-111 and ADR-134 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/Overlays/**`
> - `desktop/Carbon.Desktop.Rendering/Feedback/{CombatTextFeed,FloatingCombatText,CombatTextKind,CombatFeedbackTracker}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/{ConstructionSiteRenderer,PlacementGhostRenderer,FootprintArt}.cs` (their labels and the progress bar only)
> - `desktop/Carbon.Desktop.Hud/HudResourceSet.cs`, `desktop/Carbon.Desktop.Hud/Elements/InteractPromptElement.cs`, `desktop/Carbon.Desktop.Hud/Targeting/{InteractionPrompt,InteractionPromptWidget}.cs`
> - `desktop/Carbon.Desktop.Ui/Fonts/{GameFontLoader,ScaledFontCache}.cs`, new files beside them for the fonts of the numbers
> - `desktop/Carbon.Desktop.Hud/Quests/QuestGoalGlyph.cs`, which moves to `desktop/Carbon.Desktop.Ui/Skin/` (D7; its callers in `Minimap/**` and `Elements/WayArrowsElement.cs` change a `using` at most)
> - `resources/localization/{en,vi}.ini` (`hud.nameplate.forge`, D9)
> - Caller edits only: `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.cs`, `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`, `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Gameplay/Interaction/InteractionController.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/{SampleStatePreview,UiPreviews}.cs` (sample states and their names only)
> - `docs/art/look.md`, `docs/art/combat-animation.md` (section 3.9), `docs/screenshots/317-names-over-the-heads/**`

## Context

277 keeps the hero's face free and gives a plate six places; 148 gave the plates their tiers. What is left to see in the pictures (`docs/screenshots/numbers-and-plates/fight-vi.jpg`, `staged-crowd.jpg`, `293-those-who-stand-about/hub_people.jpg`) and in the code:

- **Text of the world does not know the UI scale.** `HudResourceSet` bakes a second set of all fonts at 1 (`WorldFontSet`) for plates, loot, building labels and numbers, and everything is drawn in window pixels. At 1080p the HUD draws at 1.5 and at 1440p and 4K at 2, but a name stays 16 px and its caption 12 px. The prompt beside it is on the HUD's scale.
- **Numbers are never drawn at the size they were baked.** The numeric face is baked at 16 px and drawn at 1.4 (a plain hit), 1.61 (taken), 1.19 (experience) and 2.38 (critical, 4 at its peak) through a linear filter. They are soft on every window; on 4K they are small as well.
- **Two rules place the text and do not know each other.** `NameplatePlacement` places plates, `LootLabelStack` lifts heaps of loot names. A loot name may lie on a plate. The reserve holds the upper 66 % of the hero, so the name of a thing at his feet lies on his legs.
- **Neighbours read as one.** Two plates are "free" when their rectangles only touch, and `DrawSoftQuad` paints two pixels outside them. The target, a hovered actor and the hero must be shown, and with no free place all go below the feet, one on the other. A step aside is half the plate's width at once, which leaves the name over somebody else.
- **A plate hides who stands behind.** Only the hero's and the target's heads are kept clear; in `staged-crowd` a villager's name lies on the wolf's eyes.
- **Too much is said at once.** Every unhurt monster within 380 units carries a diamond, an unhurt elite a full bar, every player two rows, the hero two rows even in a fight, where the player frame says the same.
- **Bars.** A bar is painted in three ways (`NameplateRenderer.DrawBar`, `PropBarRenderer`, `ConstructionSiteRenderer.DrawProgressBar`), in colours of their own and not the HUD's `HpFill`. The red of a monster turns orange under 45 %, close to the colour of a boss's rank. The rim of an attacker pulses 18 radians a second. The bar of a building site is drawn in the world, so the night darkens it while its label stays bright.
- **Numbers start 34 units over an actor's position** (critical 38, taken 20 and beside the hero) whatever its size: over a slime's head, in a boss's belly, and on the health bar of whoever is as tall as the hero.
- `NameplateLayout` (521 lines) decides who has a plate, what it says, how tall a figure is, what must stay clear and where the plate goes. `Layout` takes 17 parameters, `WorldEntityOverlayRenderer.DrawGeometry` 21.
- **A fault of the prompt:** `InteractPromptElement.TryGetPrompt` turns `Thing` and `Hero` into canvas units and forgets `HeroPlate`, so at any UI scale but 1 the prompt avoids a place where the hero's name is not.

There are no speech bubbles and no marks of quests over heads today. The client already knows whom a quest sends to (`IQuestSession.IsGoalNpc`).

316 splits `WorldSceneRenderer`, `HudOverlayRenderer` and `WorldGameplayScene`; whichever comes second takes what the other left, and the caller edits go where 316 has moved the lines.

Take the scenarios of task 5 first, on the base, and look at them. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules of every look prompt; read it. The ones that decide here:

1. EMPTY SPACE IS CALM. A mark stands for something the player can act on; one focal point, and that is the target.
2. SILHOUETTE FIRST. Rank is a number of diamonds, never a colour alone. A face is worth more than a word over it.
3. PALETTE of the UI for bars and words: `UiPalette`, no colour of an overlay's own but the numbers' and the ranks'.
4. MOTION HAS WEIGHT: positions on whole pixels. ReduceMotion stops slides and pops and leaves fades and the numbers' plain rise. ReduceFlashes makes a pulse a steady state.
5. BUDGET: 0 bytes a frame, no new draw call but those of D3, at most +0.3 ms CPU p50.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, who says what.** One pure table (kind, rank, distance, target, hurt, attacked lately, in a fight) answers what is shown; nobody else asks a rank or a distance. The night rule of ADR-068 and the arrival rule of ADR-134 stay in front of it.

  | Who | Always in reach (380) | Near (160) | Target or under the pointer |
  | :--- | :--- | :--- | :--- |
  | Normal monster | nothing; hurt: small bar; attacked lately: name and bar | | level, name, bar |
  | Veteran | one diamond; hurt or attacking: name, bar | | level, name, bar |
  | Elite to boss | diamonds and name; the bar only while hurt or attacking | | level, name, bar |
  | Player | guild tag and name; bar while hurt | the title row | title row and bar |
  | Pet | bar while hurt | name in caption size | name, bar |
  | Villager | the quest sign (D7) | name | name |
  | Hero | title and name at rest; in a fight nothing | | |

  A fight is a monster locked, or a blow given to or taken from one in the last 6 seconds; the pointer over a monster is none. The hero's plate fades as others do. Setting `ShowRealmTitles` off hides title rows and the hero's plate, as today.
- **D2, one scale.** What floats over the world uses the HUD's fonts and the HUD's UI scale. `WorldFontSet` and its atlases go. Lengths are in layout units and one small value turns them into whole window pixels (a line is never thinner than one). **The trap:** `TextLayoutEngine` rounds a letter to one texel of its font, so a set baked at 1.5 is sharp only under the HUD's projection, not at a text scale of 1.5 in window pixels. The lantern glass shares the geometry batch and must not change; the labels of the ghost and of building sites share the text batch and follow, and so does the "saving" notice of the scene, which draws with the world's font in window pixels.
- **D3, numbers at the size they are baked.** Three sizes: 16 (experience and pulses of a status effect, the numeric face there is), 24 (dealt, taken, healed, words) and 40 (critical; ASCII is enough). The last two are baked at 24 and 40 times the UI scale, for the world only and not for the menus, again when the scale or the language changes and never while drawing. A settled number is drawn at text scale 1 on a whole pixel; only the pop of 160 ms scales it. Each size has an atlas of its own, so numbers are drawn size by size and not by age across sizes: at most two draw calls more, and only while all three sizes show. The lines of a column (`LineHeight`) follow the sizes, in units.
- **D4, a number starts beside the head.** It takes the drawn height of who was hit, from the one place that knows it (D8), and starts at the edge of the figure on the side it drifts to, never on the plate; a critical one stands over the plate. Colours, sums, paths and the plain rise of ReduceMotion stay. Where the figure is gone it starts as today.
- **D5, one placement.** Plates and heaps of loot names go through one solver. `LootLabelStack` still forms the heap (four names, `+n`, the rarest nearest to the icon) and hands it over as one block; its lifting goes. Order: target, live plates by distance, loot, leaving plates.
  - Free means 4 units of air to other plates and to what is kept clear: the hero's whole figure, his badge or catch, the target's head, mast and sail.
  - The places in order: own; aside in the same row by exactly what is needed, at most a third of the width, to the nearer side; one row up; two rows up; below the feet.
  - A place that covers the face of another player, a villager or a monster from elite up comes after all places that cover none.
  - A plate keeps its place, and its side, until that is taken or a better one was free for 0.4 s (today's rule). While it is aside, the distance follows the neighbour without a glide; a change of place glides 120 ms, or jumps with ReduceMotion.
  - When nothing is free, the target's plate alone is shown all the same, and the hero's at rest. A hovered actor beside a locked target yields.
- **D6, one bar.** One painter for health, wear of trees and rocks, and building: `BarRim`, `BarTrack`, a fill lit by `BarHighlight` on top and closed by `BarShade` below, what was just lost in brass until it runs out. Heights 8 (target, with quarter marks), 5 and 4 units. Monsters `HpFill`, a shade lighter if it drowns at night, at any health; players and pets `#60A880`; building ember, taking down `#BC4C52`. The rim of an attacker is `#BC4C52` for as long as the blow lasts and does not pulse. A site's bar moves to the overlay, under its label.
- **D7, whom a quest sends to.** The villager of `IsGoalNpc` wears the goal's sign of the map over the name (`QuestGoalGlyph`: the gold diamond with a dark dot), 10 units wide, seen from 380 units away. It does not bob, and no rank diamond is as large or has a dot. No other sign over a villager: the trade is read from the figure (186).
- **D8, the parts.** `NameplateLayout` falls into: who says what (D1); how tall a drawn figure is and where its head stands (used by plates, numbers and tests); what must stay clear; what a plate says and measures; the frame, which calls them. What a frame hands to the overlays is one record, not 17 to 21 parameters. The tag of a player and the level of a monster are one leading word with its own colour (the tag muted), so `NameplateTitle` needs no second case.
- **D9, words.** Name in the UI font, title row and pet in caption, a boss in the display font at the target only. The soft shade behind a text stays, but only as wide as its row: a short name under a long title darkens no more than it needs. The forge hint leaves the name and stands in the title row over a smith within reach (`{key_forge}` and the word): his prompt offers the trade, so nothing else says which key opens the forge.
- **D10, the prompt.** `HeroPlate` is turned into canvas units like its neighbours. The prompt learns the box of its thing's text, not only its top, and stands clear of a name that went below.

## Tasks

1. On the base: the pictures of task 5, and with `CARBON_FRAME_STATS=600` the figures of `village` (`graphics_perf.txt`), `smoke_fight` (`smoke_scenes.txt`), `plates_fight` and `hub_people`, three runs each at 1280x720 and 1920x1080; the bytes of all atlases in a world at UI scale 1, 1.5 and 2.
2. Tests first, red where they name a fault:
   - The_table_says_what_each_actor_shows (every row of D1; it takes the place of `Tier_OfAMonster_FollowsTargetRankAttackAndHealth`, where an unhurt normal monster still has a diamond)
   - Two_neighbours_keep_air_between_their_names
   - A_plate_steps_aside_no_further_than_it_must
   - Two_who_walk_past_each_other_never_swap_places_twice (positions of 240 frames, no jump without a glide)
   - A_plate_prefers_a_place_that_covers_no_face
   - A_loot_name_lies_on_no_plate_and_not_on_the_hero (a drop at his feet too)
   - Everything_over_the_world_stands_on_whole_pixels (0.75, 0.875, 1, 1.25, 1.5, 2; bars, shades and letters)
   - A_settled_number_is_drawn_at_the_size_it_was_baked
   - A_number_starts_beside_the_head_of_whoever_was_hit (slime, hero, boss)
   - The_heros_name_leaves_in_a_fight_and_comes_back
   - A_prompt_clears_the_heros_name_at_every_ui_scale
   - Placing_64_plates_allocates_nothing stays, now with loot heaps and faces
3. D8 as a move that changes no picture, then D2 and D3, D5, D1, D6, D4, D7, D9, D10: one commit each, with the old code deleted in it.
4. Take captures often, look at them at full size, and go on until they are beautiful, not only correct.
5. Captures before and after, Vietnamese client, 1280x720, the first four at 1920x1080 and 3840x2160 as well: plates_fight, party_fight, village_meeting, hub_people, loot_row, loot_row_night, ticks_two, cast_badge, pet_fight, boat_up, target_monster, rift_boss, act_build_25, r4mon_savanna_nt, interact_trade; new: a heap at the hero's feet beside a villager, and a staged crowd (two villagers side by side, elite, boss, three players, one with tag and title). 24 frames of the crowd walking past each other show that nothing jumps, and the same with Reduce Motion.
6. The rules in `look.md` ("Nothing on the hero") and in section 3.9 of `combat-animation.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown when is a pure function of time and state, apart from the class that draws it; a rule stands once. At most seven constructor parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it, no switch between old and new.
- One text path: letters are drawn with the methods 305 left; no second outline, no shadow trick.
- No wire, stored-form or server change; no new setting, package or project. Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 2 pass, and those that name a fault failed before.
- [ ] `git grep -nE "WorldFontSet|DrawProgressBar" -- desktop tests tools` finds nothing, and one class paints bars over the world.
- [ ] No type under `Overlays` has more than 250 lines, and no method there more than seven parameters.
- [ ] 0 bytes a frame, no more vertices than the base in the four scenes of task 1 and no more draw calls but the two of D3, CPU p50 inside +0.3 ms; the atlases are no larger than the base's at UI scale 1, 1.5 and 2.
- [ ] Reduce Motion, Reduce Flashes and Low are each covered by a test or a capture. The pull request shows the pictures of task 5, the figures of base and branch, and what was not run.
- [ ] No existing assertion got weaker; those D1, D3, D4 and D5 change on purpose are listed with the new value. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/smoke.sh /tmp/smoke
tools/ci/verify.sh --merge-master
```

## Out of scope

- Speech bubbles, emotes, titles or names of villages; the progress of a furnace over it (the client is not told unless its window is open)
- The target card and the boss bar at the top, the glass plate of a catch beyond its scale (294), status badges, the party frame
- Which target is chosen, the zoom of the camera, how loot lies on the ground (310), the look of building sites beyond bar and label. Faults you find: list them in the pull request, do not repair them.
