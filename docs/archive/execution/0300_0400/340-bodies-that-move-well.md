# 340 — Bodies that move well

> **Type:** feat
> **Scope:** desktop, resources/art
> **Depends on:** 318, 322, 325, 330 part 2. Not on 317, 324, 326, 333 or 338: where one of them has landed, start from it.
> **ADR:** ADR-179 (a build lends its gestures), written here, Accepted by delegation of the owner; it amends D1, D2, D4, D5 and D7 of ADR-063
> **Declared paths:**
> - `resources/art/builds/**` (new), `resources/art/{characters,monsters}/**` (clips and keys, no shapes), `resources/art/README.md`
> - `desktop/Carbon.Desktop.VectorArt/Animation/**`, `desktop/Carbon.Desktop.VectorArt/Compilation/**`, `desktop/Carbon.Desktop.VectorArt/Dtos/**`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/VectorRigRenderer.cs` (the layers it hands on)
> - `desktop/Carbon.Desktop.Rendering/World/Actors/**` (not `ActorStatusPainter`, `GroundMarkerRenderer`, `FiguresInView`, `MonsterRankLight`)
> - `desktop/Carbon.Desktop.Rendering/Feedback/ImpactPresenter.cs` (where a blow came from)
> - Pets: `desktop/Carbon.Desktop.Networking/Replication/{PetSettling,PetRepose,RemoteFrameSession}.cs`, `desktop/Carbon.Desktop.Abstractions/World/{PetAct,PetPosture}.cs`
> - Caller edits only: `desktop/Carbon.Desktop.Networking/Session/MultiplayerSession.cs`, `desktop/Carbon.Desktop/Menu/Backdrop/CampFigures.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**` (names in lists)
> - `tools/audit/art_entries.py`, `tools/screenshots/Carbon.ScreenshotTool/**`, `tools/screenshots/scenarios.txt`
> - `docs/adr/ADR-179-*.md`, `docs/adr/ADR-063-*.md` (the pointer), `docs/art/combat-animation.md`, `docs/gameplay/pets.md`, `docs/modding/README{,.vi}.md`, `docs/screenshots/340-bodies-that-move-well/**`

## Context

Much is good and stays: arrivals (222), acts of the hands (223), the blows (318), a pet that sits and shakes itself, villagers who work with their hands in loops of 9 to 14 s with rests (186, 293; `293-those-who-stand-about/five_at_work.jpg`). The animals under riders have weight: they sink as they start, brace as they stop, flick an ear and gallop with a `run` clip (`MountStride`, `MountIdleLife`; `mounts-alive/film_wolf.jpg`). Everybody else has none of that. Read on master 8782eb21e and seen in `docs/screenshots`:

- **One breath for all.** 34 of the 45 monster rigs own an `idle` of 0.6 to 2.4 s, nearly all with three to five keys: body and head go down and up. The other 11 borrow one. The hero's has three keys in 1.4 s. Nobody looks round, and a pack breathes at one speed, apart by `NetworkId % 7 * 0.13` s only.
- **Start and stop have no weight.** From `idle` to `walk` and back there is a cross-fade of 0.1 s and, on 22 rigs, a cape or tail on a spring. The body goes from 0 to 168 units a second upright.
- **A turn is a cut.** The drawn direction is `DirectionExtensions.FromVector` of this frame's facing. East to west mirrors the figure between two frames, and one that walks along the edge of an octant flickers between side and back.
- **Feet slide.** ADR-063 D4 ties the phase to the distance, but `strideLength` was chosen so that a clip runs at its own length at the full speed of its species (45 kinds: ratio 0.59 to 1.46, most 1.0). The ground covered in a loop, over twice the sweep of a foot, is 14.8 for `shore_crab`, 18.5 for `sand_crawler_hatchling`, 13.0 for `crypt_spider`, 8.1 for `tundra_yeti`, 9.2 for `sun_scarab_pharaoh`, 5.1 for the hero, 4.0 for `frost_wolf`, and 3.0 for the villagers, who look right. The stride ignores the size drawn: a pet at 0.65 of its height and a mythic at 1.24 take the same steps, and `gnoll_warchief` (62 high) those of the `gnoll_raider` (46).
- **Patrol and chase are one picture.** `PatrolState` walks at 0.6 of the speed, so a patrol is the chase in slow motion. No monster has a `run`, and `RunStrideRatio` (1.3 times the clip's speed) is reached by one kind of 45. `anim_locomotion.jpg` hides it: its sheet uses 250 and 450 for the hero, the game 180 and 300 (`MovementSystem`).
- **Nobody shows what it feels.** A wolf that sees the hero, one that gives up and walks home, and one with a tenth of its health have the same clip.
- **A hit is over under its own white.** `MonsterHurtPose` peaks at 40 ms and is under a fifth at 100 ms, while the flash covers 160 ms (`hero-figure/anim_hurt.jpg`). It is one pose for all: 0 of the rigs have the `hurt` clip ADR-063 offers, no leg gives way, and a slime only gets wider. The shove goes against the facing (`HurtRecoil`): **a monster struck from behind jumps towards the one who struck it.**
- **Deaths are transforms, not bodies.** `blow-and-fall/death-after.jpg`: the wolf is its standing picture pressed to 35 % height, the golem and the Rootwarden their standing pictures turned by 80 degrees, arms and legs as in life.
- **A pet is never glad.** `PetAct` knows sitting and shaking; food, a new level and a won fight change nothing in it.
- **The code that would carry this is not one place.** `ActorAnimationTracker` keeps 23 fields for five duties (clip change, stride, springs, which mount was seen, how high a horse flies). `LocalActorPresenter` and `RemoteActorPresenter` each choose the clip, ask for stride and springs and build the layers in their own way; `FallenPose`, `ActLegs` and `MountChoreography` ask again.

What the client cannot know: the server has no state "searching" and does not send that a monster has noticed or given up. D6 reads both from what is seen; a wrong reading costs a gesture and nothing else.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

The ten rules of `docs/art/look.md` hold, above all: motion has weight (anticipate, strike, settle), silhouette first, empty space is calm. What a body feels is read from the body: no mark, bubble or icon over a head.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Times, angles and sizes are where to start from: change one when the picture is better for it, and say so.

- **D1, a build lends its gestures.** Seven builds, one art file each in `resources/art/builds/`, read by the loader before any rig (a mod's rig names one of these seven): `person`, `giant`, `beast`, `crawler`, `flyer`, `swimmer`, `ooze`. A build holds gestures (small clips that are *added* to whatever runs, like the hurt pose today) and its weight (how far and how long it sinks, braces and staggers). Every hero and monster rig names its `build`; a missing or unknown word is refused with the file's name, as `arrival` is, for mods too. A rig may have a gesture of the same name of its own, and that one wins. A villager's rig is a `person` without saying so, for start, stop and turn; its files stay. Offsets scale with `designHeight`. No class and no `switch` knows a species.
- **D2, how a figure moves is asked once.** One class answers per figure and frame: drawn direction, clip, time and layers. The hero, the others, the mounts and the pose a dead one falls from all ask it. What it remembers stands in parts with one duty each (clip change, stride, springs, turn, weight, mood, the last hit), kept as values under one id and forgotten together; what a mount was and how it flies go to the mount's own classes. `ActorAnimationTracker` goes. `MountStride.Sink` and `Brace` become the rule of weight for everybody and stand once.
- **D3, start, stop and turn.** *Start*: 0.12 s, the body sinks by one art pixel and leans 5 degrees into the way. *Stop*: 0.18 s, it leans 4 degrees back and settles. Seen from front or back there is the dip only. A `giant` takes 1.6 times as long, a `flyer` tilts and does not dip. *Turn*: between east and west lies one picture of 66 ms from the front (from behind when the new way goes up); a boundary between two views has 8 degrees of slack on either side. Whoever strikes, winds up, works, fishes or is hit faces their way at once. Aim, light, trail and everything else that asks where a figure faces keep today's answer; only the body turns later.
- **D4, feet that hold.** `strideLength` is set for the pace of a patrol (0.6 of the speed in `monsters.json`), and is scaled by the height drawn over the height the clip was made for. A rig that borrows its clips and cannot hold with them (`crypt_warden` has 82 of the 138 its lender has) gets a `walk` of its own. At that pace a rig with legs covers at most 3.2 times twice the sweep of its feet per loop, in at most 2.6 loops a second; where both cannot hold, the legs swing wider. The hero keeps his cadence and swings wider, down to 4.2. What flies, swims or hops is judged by eye.
- **D5, a chase is a run.** Above 1.3 times the patrol pace of its own species a monster or pet runs, whatever its size or whose clip it borrows; the speed comes from the monster catalog the client holds (`IWorldCombatView.Monsters`). The hero and other players run above 1.3 times the speed of their `walk` clip, as now. `frost_wolf`, `thornback_boar` and `shade_panther` get a gallop as `run` (gather, stretch, all four off the ground once; the hound borrows it). Any other rig runs its `walk` with a stride and a leg swing 1.4 times as wide and the lean there is. One rule, no clip per species.
- **D6, moods, read from what is seen** by a pure rule over gait, health, attack phase and the nearest living player:
  - `notice` (0.35 s): it was calm in view for half a second and now runs at a player within 400 units, or starts an attack. Head up, ears or arms with it, then down into the run. The legs run on beneath it.
  - `give_up` (0.7 s): it hunted for a second, now goes away from the nearest player for half a second, and has not attacked for 2.5 s. The head shakes once and sinks; it stays low until it stands or hunts again.
  - `weary`: a living monster under 30 % of its health, no boss. Head and shoulders low, breath 1.5 times as fast, a deeper dip in the step; gone as soon as it strikes, back 1 s after.
  - Nothing is shown for searching: there is no such state.
- **D7, waiting is not one breath.** Each figure breathes at its own speed, up to 12 % faster or slower by its id. After 4 s of standing it does one of its build's two small acts (looks round, scratches, stretches, folds a wing, shifts its weight), then rests 5 to 11 s; id and clock choose, as in `MountIdleLife`. Two neighbours within 80 units do not act in the same second if it can be had without a list. Heroes do it after 6 s. A step, a blow or an act ends it within 0.1 s. Villagers and mounts keep what they have.
- **D8, a hit moves the body that is hit.** Two gestures per build, `hurt_front` and `hurt_back`; the side is where the blow came from: from the hero for the hero's own, else the front. The shove goes away from the blow. The legs give way: one foot steps back, an ooze dents on the side of the blow, a flyer drops and catches itself. The peak stays at 40 ms; the way back takes until 280 ms, so that it is seen after the white. The last hit therefore has a clock of its own: `HurtWindow` stays 160 ms, for the white hangs on it. A blow under 5 % of the health is half as strong. Bosses at 40 % and an attack that is under way at 30 % stay as they are, also with the timing of the strike.
- **D9, a body falls and lies.** `fallen_front` and `fallen_back` per build, by the side of the killing blow. *Collapse*: legs give way first, then the trunk; the body lies on its side or belly with its limbs spread, at full size, and the squash to 35 % goes. *Topple*: the knees break at a third of the fall, the arms arrive after the trunk and lie loose. *Splat* and *dissolve* stay. `MonsterDeathTimeline`, dust, squares, loot and sounds keep their moments. A body stays inside 1.3 times its standing width or height, whichever is more, and its head never lies under the ground line.
- **D10, a pet is glad.** `PetAct.Glad`, 0.9 s, decided by `PetSettling`: when the player's own pet has been fed or has reached a new level (`PetResult.Fed`, `LevelUp`), and when a fight any pet took part in ended within 3 s and it stands. A new level gives the pet a new body with a new network id: the gladness goes to the body the view names, once it is there. Of another's pet the client does not learn the level's moment. Two hops, tail or wings or fists with them; from every view another silhouette than the shake. Once in 20 s at most, and a step ends it. `PetSettling` is handed the pet view; the session of the pets does not change.
- **D11, settings.** Reduce Motion: no small acts, no weight, no picture in a turn, no `notice`, `give_up` or `glad`; a hit bends the bones without a shove, and a dead one stays as it was struck, as today. `weary` is a stance and stays. Low: no small acts; all else, for it adds no shape. Reduce Flashes changes nothing here.
- **D12, budget.** Poses move shapes and add none: `smoke_fight` stays within 500 vertices of the base (it has about 95,000 of its 103,000), `frame-budgets.json` is not raised, no new draw call, 10 bytes a frame, CPU p50 at most +0.1 ms with 60 figures in view.
- **D13, two pull requests**, one session: first D1 to D5 and D7, then D6 and D8 to D10. D11 and D12 hold for both.

## Tasks

1. On the old code, kept for the pull request: the film strips of `tools/screenshots/filmstrip.sh`, the strips and scenes of task 4 as far as the old code can show them, `smoke.sh`, and the table of D4 for all rigs, made by the test that later holds it. Correct the speeds of the locomotion sheet first: they come from `MovementSystem` and `monsters.json`.
2. Tests, red first where they name a fault:
   - `Every_hero_and_monster_names_a_build_and_an_unknown_one_is_refused`
   - `The_feet_of_every_legged_rig_hold_at_patrol_pace`, and `A_small_pet_takes_small_steps`
   - `A_patrol_walks_and_a_chase_runs_for_every_species`
   - `Turning_round_passes_through_the_front_once`, `An_attack_faces_its_aim_in_the_first_frame`, `A_heading_on_an_edge_does_not_flicker`
   - `Two_of_a_pack_do_not_breathe_together`, `A_step_ends_a_small_act`
   - `A_monster_struck_from_behind_goes_away_from_the_blow`, `A_hit_is_still_seen_after_its_white`
   - `A_fallen_body_keeps_its_size_and_spreads_its_limbs` (every rig, both sides)
   - a table for the moods: calm, noticed, kiting archer, fleeing with little health, walking home, entering the view in mid-chase, the march of a base defence; each with what is shown
   - `A_fed_pet_is_glad_once`, `A_pet_with_a_new_level_is_glad_in_its_new_body`, `The_hero_and_another_player_move_alike` (same speeds and turns in, same clip, time and layers out)
   - Reduce Motion, Low, and `Sixty_moving_figures_allocate_nothing`
3. D2 first with no picture changed: compare bones and clip times before and after over a scripted walk, fight, ride and death. Then D1, then the others, each its own commit that deletes the old code. Look at every strip at full size and in solid black, and go on until a stranger can name what each figure does and which way it was struck, not only until it is correct.
4. Pictures, before and after one above the other:
   - Strips, one row per build and eight moments: `anim_locomotion` (patrol and chase at the true speeds), new `anim_weight` (start, stop, turn), new `anim_waiting` (both acts), new `anim_moods` (`notice`, `give_up`, `weary` standing and walking), `anim_hurt` and `anim_death` (struck from the front and from behind, an ordinary one and a boss), and `glad` on the sheet of the pets. Each has its row in black.
   - Live, 1280x720, Vietnamese client, `GRAPHICS_QUALITY=high`, as frame series (`CARBON_CAPTURE_FRAMES`): `monsters_near`, `monsters_far`, `monsters_night`, `r4mon_tundra`, `combat_sword`, `pet_ahead`, `pet_fight`, and new scenarios: a pack that waits, a wolf that notices, chases and gives up, a pet that is fed.
   - At most 14 files of 200 KB under `docs/screenshots/340-bodies-that-move-well/`.
5. ADR-179 (what a build is, why added clips and not one file per species, why moods are read and not sent, the order of the layers), the pointer in ADR-063, a section "How a body moves" in `docs/art/combat-animation.md` with its §2 and §3.10 made true, `docs/gameplay/pets.md`, the keys in the art README and both modding guides, and `art_entries.py`, which reports a rig without a build.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown when is a pure function of time and state, apart from the class that draws it; a rule stands once; more partial files are not a split. A type you add has at most seven constructor parameters and 250 lines, and no presenter is longer than before.
- Old code goes in the commit that replaces it: no forwarding member, no `Obsolete`, no fallback for a rig without a build, no interface with one implementation.
- The server owns where a figure stands, whom it hunts and when it strikes. No engine, server, wire or stored-form change; nothing drawn moves a figure off its place by more than the shove of today.
- The eleven bones of ADR-063 stay: no bone hierarchy, no foot planting, no blend tree.
- Clips and phase marks of 318, the poses of the acts (223), the cast (294), boats, arrivals and the loops of the villagers stay as they are.
- 0 bytes per frame in steady state; the budgets of D12 with `CARBON_FRAME_STATS=360`, base and branch.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 2 pass, and the pull request lists which were red before.
- [ ] `git grep -nE "ActorAnimationTracker|WriteProceduralPose|CollapseScaleY" -- desktop tests tools` finds nothing, and no code under `desktop/` compares a species to choose a gesture.
- [ ] The table of D4 stands in the pull request before and after, and no rig misses it.
- [ ] In the black rows one can tell patrol from chase, weary from fresh, front from behind, and glad from shaking.
- [ ] The pull request shows the pictures of task 4 and the frame figures of base and branch; the scenes of `frame-budgets.json` keep their budgets.
- [ ] Reduce Motion and Low do what D11 says, each with a test and a strip.
- [ ] No existing assertion got weaker, except those that pin what D4, D8 and D9 change (keyframe baselines, the collapse to a third), which the pull request lists. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/screenshots/filmstrip.sh /tmp/strips
tools/screenshots/smoke.sh /tmp/smoke
tools/ci/verify.sh --merge-master
```

## Out of scope

- The shapes, faces and colours of any figure; new species; new sounds.
- Attack poses and zones (318), shots and spells (325), signs of a status (330), names and plates (317).
- A state of searching on the server, or a bit on the wire for moods.
- What the hands of villagers do, how mounts walk and stand, how a hero jumps, swims, sits or sleeps.
- Other faults you find: list them in the pull request, do not repair them.
