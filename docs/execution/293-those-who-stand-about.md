# 293 — Those who stand about

> **Type:** feat
> **Scope:** engine, server, desktop
> **Depends on:** 223 part 2
> **ADR:** none (ADR-104, ADR-111 and ADR-112 keep their rules)
> **Declared paths:**
> - `engine/Carbon.AI/Components/**`, `engine/Carbon.AI/States/PatrolState.cs`
> - `engine/Carbon.Creatures/Pets/**`
> - `server/Carbon.Application/World/Actors/VillagerSpawner.cs`, `VillagerBody.cs`
> - `server/Carbon.Application/World/Pets/PetMovement.cs`, `PetCompanion.cs`, `PetFight.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/**`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/**`, `desktop/Carbon.Desktop.Rendering/Water/CreatureLights.cs`
> - `desktop/Carbon.Desktop.VectorArt/**` (only what a light held in the hand needs)
> - `resources/art/npcs/{village_guard,master_blacksmith,elder,auctioneer,fortune_teller}.cvg.json`
> - `resources/art/monsters/{wild_slime,plains_stalker_hound,thornback_boar,frost_wolf,bloom_moth,rock_golem}.cvg.json`
> - `resources/art/README.md` (its line on the clips of villagers)
> - `tools/screenshots/**`, `docs/art/**`, `docs/pets.md`, `docs/villages-and-traders.md`, `docs/screenshots/**`
> - `tests/engine/**` (new files), `tests/server/Carbon.Host.Tests/**` (new files), `tests/desktop/**`

## Context

Part of this already exists (prompt 186); do not build it again:

- `VillagerGaze` turns a standing villager to the local hero within `StationReach.NpcPx` after 80 to 200 ms, and south again once the hero has been more than 32 px further for 1.6 s. It does nothing while the villager walks.
- Ten villager files have a `look` (the masked rift keeper has none), a lamp at the belt that lights after dark, and one `idle` loop of 9 to 14 s with the work of the trade (`VillagerArtTests.Drawn`).

What makes them feel dead or nervous all the same, read in the code:

- **They never settle.** `PatrolState.WaitTicks` is 20 ticks (0.67 s at 30 Hz) for every actor. A trader has `Patrol = 6` px (`SettlementCast`), `PatrolSteering.ArrivalRadius` is 4 and its pace is 24 px/s: about once a second it takes a step of a few pixels. A work loop of 9 s is cut up by these steps.
- **A step breaks the gaze.** While `ActorGait.IsDrawnWalking`, `VillagerGaze` drops its look, so the trader the hero is talking to turns to the direction of its step and back again, over and over (by reading; show it in task 1). After a step with nobody near it also stays turned that way, sometimes with its back to the customer: it turns south only after standing 1.6 s, which it never does.
- The guard, blacksmith, elder, auctioneer and fortune teller were left out of 186: idle loops of 1.1 to 6 s that repeat without a rest (the smith hammers without end), no `look`, no lamp. `VillagerArtTests.Rig_WithoutALook_DrawsAsBefore` pins their vertices.
- The `lights` of a rig have fixed places on the figure (`CreatureLights`): a light in a moving hand is new.
- Villagers do not notice each other. The guard (64 px) walks past the scroll merchant and the fortune teller, who stand beside the keeper.
- A pet (`PetMovement`) has one place, `PetHabits.Heel`, and one picture besides the walk: `idle`. It is put away while the owner swims, so it only ever wades.

There is no farmer among the archetypes. No villager has a home: every post is a place of service or of the watch, and a patrol walks in straight lines only.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

The ten rules of `docs/art/look.md` hold, above all: square art pixels, silhouette first, one focal point per screen (a village at rest is calm: acts have long rests between them), Reduce Motion, Low, 0 bytes a frame. Names in brackets below are capture scenarios.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Times and distances are where to start from: change one when the picture is better for it, and say so.

- **D1, villagers rest.** How long a patroller rests at a waypoint is part of its brain, not a constant of the state. A villager rests 5 to 12 s, drawn from the tick and the entity, never the world seed. A waypoint within the arrival radius is no step, so it may rest twice in a row. `VillagerSpawner` has seven constructor parameters already: the tick rate, if needed, comes in `VillagerBody`. Monsters keep 20 ticks exactly. Who walks how far does not change.
- **D2, one class says whom a standing villager looks at**, in this order: the hero near enough to talk (as today); else another standing villager within 80 px, for 4 to 6 s, then not again with anyone for 30 s; else south, after 2 s of standing. Both of a pair turn, and end together. What is a matter of chance comes from a hash of the two ids and the client's clock. A walking villager looks where it goes. It replaces `VillagerGaze`; it stays client only.
- **D3, the five others work by the rules of 186**: one loop of 9 to 14 s, rests of 3 to 8 s, a key pose at time 0 that reads with Reduce Motion. Smith: three or four strikes with sparks at the contact, then he wipes his brow. Elder: leans on the staff with both hands, strokes the beard. Guard: rests on the spear, looks left and right. Auctioneer: taps the gavel in the palm, reads the list. Fortune teller: turns a card. Each gets a lamp like the others; faces are not part of this. The pinned vertex counts of these five go; the budget, loop and still-feet rules of `VillagerArtTests` then hold for them too.
- **D4, after dark the guard carries his lantern in the hand**, standing and walking; its light moves with it. Nobody else changes by night, and nobody changes place.
- **D5, a pet at rest sits** (clip `rest`: moth and slime settle their own way) after it has stood for 4 s, and faces the way the nearest player within 64 px faces. It rises in the frame it moves or fights.
- **D6, a pet shakes itself** (clip `shake`, a few drops) for 0.8 s when it has come out of the water and stands.
- **D7, a pet runs ahead.** While the owner walks for a while, now and then the pet goes up to 64 px ahead of them for about 1.5 s and comes back to the heel. When and how far is a pure rule in `engine/Carbon.Creatures/Pets`, from the pet's network id and the tick. A target beats it; standing still ends it, and it never runs onto blocked ground, over a ledge or into water it would have to swim: then it stays at the heel. The server decides it, because the pet's place is the server's.
- **D8, two pull requests**, one session, one branch each: first the villagers (D1 to D4), then the pets (D5 to D7). D9 holds for both.
- **D9, Reduce Motion and Low.** Reduce Motion: villagers still turn (one change of picture), loops hold their first pose, the pet holds the sitting pose, no shake, sparks or drops. Low: no sparks or drops. D7 is movement in the world and stays.

## Tasks

1. Before any change: a recorded run of one village and Skyhaven for 60 s of ticks (how many steps each villager takes, how long it stands between them, deltas sent for villagers) and of a pet behind a walking and a standing owner; a failing test that a trader taking its patrol step with the hero beside it keeps looking at the hero; captures (village_temperate, village_night, stall_night, hub_people, pet_beside).
2. D1, then D2, with their tests. A villager's step with the hero within reach no longer turns it away: after D1 steps are rare, and D2 must also hold its look through a step shorter than half a second.
3. D7 with table tests of the rule and a world test.
4. D3 to D6 with D9, one commit each. Look at every film and capture at full size and in solid black; go on until a stranger can name what each one does.
5. Figures of task 1 again, tick time and sent bytes with the load bots near a village, frame figures (`CARBON_FRAME_STATS=360`). Captures before and after, Vietnamese client, 1280x720 and English at 1600x900, `GRAPHICS_QUALITY=high`: village_temperate, village_desert, village_snow, village_swamp, village_night, hub_people, pet_beside, and new ones for two villagers meeting, the guard by night, and a pet sitting, ahead and shaking. Film strips for each new motion.

What the tests prove (the failing ones first; name them `Method_Scenario_ExpectedBehavior`):

- A_trader_that_steps_keeps_looking_at_the_hero_beside_it
- A_villager_rests_between_five_and_twelve_seconds
- A_monster_patrols_as_before (the recorded AI run stays unchanged)
- Two_standing_villagers_face_each_other_and_part_together
- The_hero_is_looked_at_before_a_neighbour
- A_standing_villager_with_nothing_to_look_at_faces_south
- Every_villager_has_a_lamp_and_a_loop_with_rests
- The_guard_carries_the_lantern_only_after_dark
- Every_tameable_species_has_a_rest_and_a_shake_clip (read from `pets.json`)
- A_pet_sits_after_four_seconds_and_rises_when_it_moves
- A_pet_runs_ahead_only_while_its_owner_walks_and_never_past_64_px
- Villagers_and_pets_at_rest_allocate_nothing (tick and frame, 60 villagers)

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown or done when is a pure function of time and state, apart from the class that draws or moves; a rule stands once; partial files are no split. At most seven constructor parameters.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation.
- No wire or stored-form change, no new packet, field or bit; no new package or project. What the client shows, it takes from what it already has.
- No allocation on the tick or per frame in steady state; no new draw call; at most +0.3 ms CPU p50 per frame.
- Chance never from the public world seed.
- Zero warnings, no suppression.
- Caller edits only, other work is in these files: `AuthoritativeWorld*.cs`, `PetLookout.cs`, `TameSearch.cs`, `PetSlow.cs`, `PetTaming.cs`, `LocalActorPresenter.cs`, `WorldActorRenderer.cs`, `PetBehaviourTests.cs`, `PetWorldTests.cs`, `PetWorldFixture.cs`.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] Each line of the test list has a passing test, named in the pull request; those for today's faults failed before.
- [ ] The pull request shows steps, standing times and villager deltas before and after (deltas are fewer), and tick and frame figures of base and branch.
- [ ] Monsters' recorded AI run did not change.
- [ ] Reduce Motion and Low do what D9 says, each with a test or a capture.
- [ ] The pictures of task 5 are in the pull request, at most 12 JPEG files of 200 KB.
- [ ] No existing assertion got weaker, but for the vertex counts of D3 and what `VillagerGazeTests` says of a step. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Villagers going home, sleeping, opening hours, new residents such as farmers: needs homes and paths, the owner decides.
- Villagers turning to other players than the local hero; speech; quest marks.
- What pets do in play (bites, traits, hunger), sitting on command, petting.
- Wild monsters' behaviour and pictures. Faults you find: list them in the pull request, do not repair them.
