# 330 — What others see of you

> **Type:** refactor (part 1), fix (part 2)
> **Scope:** server, contracts, engine (one table), desktop
> **Depends on:** part 1: 200 (all parts), 206, 318; part 2: part 1, 325, 326 part 2
> **ADR:** ADR-169 (part 2; Accepted by delegation of the owner). ADR-004, ADR-043, ADR-067, ADR-073, ADR-111 and ADR-135 keep their rules; ADR-067 gets a dated line
> **Declared paths, part 1:**
> - `server/Carbon.Application/World/Replication/**`, `server/Carbon.Application/World/Monsters/**`
> - `server/Carbon.Host/Networking/Sinks/EntityReplicationSink.cs` and new files beside it
> - Caller edits only: `server/Carbon.Application/World/Hosting/**`, `server/Carbon.Application/World/Arenas/ArenaGrounds.cs`, and the files under `server/Carbon.Application/World` that write into `Pending.Recipients` by hand
> - `tests/server/Carbon.Host.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**`
>
> **Declared paths, part 2:**
> - the paths of part 1, and `server/Carbon.Application/World/Projectiles/**`, `server/Carbon.Application/World/Combat/ProjectileImpactService.cs`
> - `contracts/Carbon.Contracts.Entities/ActorVisualEffectMask.cs`, `contracts/Carbon.Contracts.Entities/S2C/EntitySpawn.cs`, `server/Carbon.Abstractions/World/Snapshots/EntitySpawnSnapshot.cs`
> - `engine/Carbon.Combat/Statuses/Config/StatusEffectDefinition.cs` (its table of signs)
> - `desktop/Carbon.Desktop.Networking/Replication/**`, `desktop/Carbon.Desktop.Networking/Player/PendingCorrection.cs`, `desktop/Carbon.Desktop.Abstractions/World/RemoteEntityView.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/ActorStatusPainter.cs`, `desktop/Carbon.Desktop.Rendering/World/Shots/**` (which side a shot is on)
> - Caller edits only: `server/Carbon.Application/World/{Actions,Combat}/**` (who fires a player's shot), `desktop/Carbon.Desktop.Networking/Session/**`, `desktop/Carbon.Desktop.Rendering/World/**`, `tools/screenshots/Carbon.ScreenshotTool/**`, `tools/screenshots/scenarios.txt`
> - `tests/{contracts/Carbon.Contracts.Tests,engine/Carbon.Combat.Tests,desktop/Carbon.Desktop.Tests}/**`
> - `docs/adr/ADR-169-*.md`, `docs/adr/ADR-067*.md` (one dated line), `docs/performance.md`, `docs/art/combat-animation.md`, `docs/screenshots/330-what-others-see-of-you/**`

## Context

Four questions stand between a change in the world and another player's screen: who sees it, what changed since the last tick, how it is packed, and on which channel it goes. Today their answers are mixed:

- **`OutboundTickBuffer` (454 lines)** is a double buffer of 30 lines and one method that knows how each of 48 kinds of message is sent. `OutboundBatch` lists the kinds twice more, as lists and in `Clear`. A new message is written at three places, and one forgotten in `Clear` is sent again each second tick.
- **Recipients** are written by hand at 14 places: remember the count, add, hand on both numbers.
- **`AoiReplicator` (250)** compares views, builds the picture of a body, folds its signs and keeps the changes of the tick.
- **`EntityReplicationSink` (440)** sends four packets, chooses the channel, cuts a batch into datagrams and hands up to twelve loose values from method to method.
- **`MonsterSpawnService` (452, 19 constructor parameters)** registers the creature systems, gives a new monster its number, gear and worth, runs summons, runs rallies, and announces attacks.

And what players are told is not always right:

- **A last word that is lost is never said again.** A body is told only in the tick in which it changed, and the batch goes unreliably. If the batch is lost in which a monster stops, `SnapshotInterpolationBuffer` keeps the last velocity: the monster walks on the spot until something else happens to it. In the same way a burning sign stays, or a health bar. The rule of `carbon-network` (unreliable state is sent repeatedly or in full) is broken.
- **An older batch counts.** `EntityDeltaBatch` carries the tick, and only the interpolation, the death of a figure and the clock look at it. Position, facing, health, signs, the own health and the correction (`PendingCorrection.Set`) take any batch. Within one datagram link Nalix drops the older one (`UnreliableSequenced`, by its documentation); when the session changes from stream to datagrams or back, the two race.
- **Weakness and blindness** have no bit in `ActorVisualEffectMask`, so nobody sees them on another player, nor on their own hero. Bits 12 to 15 are free.
- **The shot of an enemy player looks like a friend's**, in a duel and in a guild war. A shot is told by its number alone, and heroes share the numbers. The client knows the opponent of a duel, not the enemies of a war.
- **A blow on somebody you do not see is shown on you.** Hits go to all within 832 units, while a body is known from 768 on, and by a blinded player from much nearer. For an unknown defender `CombatHitSession` takes the place of the own hero: the number and the impact appear over the wrong head.
- **`ProjectileImpactService`** gives a status the number of the shot's picture as its source; every other skill gives its own id. The client shows the source of monsters only, so nobody has seen it yet. The roll for the status stands there twice.

A piece half taken down whose builder dies or leaves is the subject of 327 (D1) and not of this prompt.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, two pull requests** from two branches, `[exec/330]` part 1 (D2 to D5) and part 2 (D6 to D11). The first message of a session names the part; without one, do the first that is not on master. Part 1 changes no message.

Part 1, the parts:

- **D2, a kind of message is described once.** A batch is an ordered list of kinds; each keeps its messages of the tick and says how one is sent. Sending and emptying walk that list, so nothing can be forgotten. The descriptions stand together by subject (bodies and fights, buildings and land, the player's own things, goods, contests, notices), but the one list of the batch gives the order, which stays exactly as it is. Callers keep writing `Pending.<Kind>.Add(...)`. `OutboundTickBuffer` is left with the two batches.
- **D3, recipients have one way in.** The batch takes one connection or a list and answers with the range. The 14 places call it. Who is asked for stays: a place asks `AreaOfInterest`, a person's onlookers ask the tracker.
- **D4, replication in three**: what enters and leaves a view and is staged for one observer; the picture of a body (its spawn and its signs); the changes of the tick, built once per body and shared by all observers. In the sink, the choice of the channel and the cutting into datagrams are classes of their own, and the head of a batch (tick, last input, own place) is one value.
- **D5, monsters in five**: the registration of the creature systems (a static class); a birth (number, watchfulness, profile, worth); the gear of a new monster; what a cry does (summons, rallies, two classes); the announced attacks. The tick calls each by its name, in today's order. Where a part would need more than seven constructor parameters it is cut again (whether a monster is an ordinary one, and what it is worth, are questions of their own); no parameter object is made only to get under the number.

Part 2, the repairs:

- **D6, the last word is said three times.** A body that changed and then stayed quiet is told again 3 and 15 ticks after its last change, as it is then; a new change starts the count again. The class of the changes from D4 keeps this. The observer's own row and place follow the same rule. A repetition is no change: it does not make a character owe a save (`PlayerReport` reads the dirty flags for that). It costs nothing for a body at rest, and no allocation. With 50 players it may add at most 3 % to the bytes sent; above that, once after 5 ticks instead of twice.
- **D7, an older word is not heard.** Each figure remembers the tick of the last row it took and refuses an older one whole. Not the whole batch: an older batch may hold a figure the newer one does not. An equal tick counts, because one tick can come in several slices. Place, velocity, facing, jump and interpolation become one class, a part of `RemoteEntityState`. The correction and the own health refuse in the same way, and a journey or a new link forgets the tick. Beware: a spawn carries no tick and is stamped with the client's clock; a row is compared with rows only, never with that stamp.
- **D8, two new signs.** `Weakened` (bit 12) and `Blinded` (bit 13), found by the keys `weakness` and `blindness`. `ActorStatusPainter` draws both within its 30 quads and in the hues the strip of the HUD has for them: weakness as a small broken blade that hangs beside the shoulder, blindness as a dark band before the eyes with a few cells of smoke. Told apart in one ink from each other and from the five of today, whole art pixels, still under Reduce Motion. No sound.
- **D9, a shot says whose side it is on.** `EntitySpawn` gets one byte at the end, `IsHostile`: true for a monster's shot, and for a shot of whoever is an opponent in the observer's own bout. The server answers it for each observer, in one class; the owner of the shot is not sent. The client draws the edge of 325 by this and no longer by the number. Onlookers of a duel see two plain shots. For everything else than a shot it is false.
- **D10, a blow on somebody unseen shows nothing**: no number, no impact, no sheet. The own kill still counts, and so does the last known place of a monster that has just gone. The server's recipients stay.
- **D11, a shot carries its skill.** What a shot may inflict (key, chance, level, skill id) is one value given to `ProjectileService.Spawn`; the source of the status is the skill, 0 for a weapon. The roll stands once, for a monster and for an opponent, with the same random keys.

ADR-169 holds D6 to D9 with their price in bytes. No opcode changes, and the protocol version stays as ADR-073 says.

## Tasks

1. Part 1, on the old code: the text of `WorldMessageStreamTests` (`CARBON_TRANSCRIPT_OUT`), and `TickTimingReport` with 50 and 200 players together and spread. Compare the text after every commit. Then tests that pass before and after:
   - `Every_kind_of_message_is_sent_once_and_in_its_order` (one of each kind staged, all sent)
   - `A_batch_is_empty_after_it_was_sent`
   - a table of births: ordinary, elite, boss, arena, raid, event boss and treasure guard, by day, by night and under a blood moon, with gear, worth and watchfulness
   - summons where the most already stand, beside a wall and in an arena
2. Part 1: D2, D3, D4, D5, one commit each at least; each deletes the old code.
3. Part 2, red first:
   - `A_monster_that_stops_in_a_lost_batch_stands_still` and `A_sign_that_ends_in_a_lost_batch_goes`, from the replicator through a link that drops one batch to the drawn view
   - `A_body_at_rest_is_told_twice_more_and_then_no_more`, `A_repetition_owes_no_save`
   - `An_older_row_changes_nothing`, `Two_slices_of_one_tick_both_count`, `An_older_batch_still_tells_of_a_figure_the_newer_one_leaves_out`, `The_first_row_after_a_spawn_counts`, `After_a_journey_a_lower_tick_counts`
   - `Weakness_and_blindness_of_another_player_are_seen`, `Every_sign_differs_in_one_ink`
   - `The_shot_of_an_opponent_is_hostile_to_the_opponent_only`, in a duel and in a guild war of two against two; `A_monsters_shot_is_hostile_to_all`
   - `A_blow_on_a_figure_out_of_sight_shows_nothing_over_the_hero`
   - `A_volley_that_poisons_names_its_skill`, on a monster and on an opponent
4. Part 2: D6 to D11, one commit each. Captures of the two signs by day and by night, on a light and a dark hero, alone and together with burning and poison, and of a duel with shots of both sides.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- Nothing allocates in the tick or in a send in steady state; `RealOutboundSinkTests`, `ServerTickAllocationTests` and `EntityDeltaDatagramTests` keep their budgets.
- The tick is not slower. The benchmark `*WorldTick*` runs the engine only and does not see replication; it is run because the engine table changes, and `TickTimingReport` is what measures this prompt.
- The world's lock is held where it is held today; sending happens after it is released. The lock of the client (`_world.Gate`) stays around what it guards.
- Every packet is leased, and every sender sets every field. Everything also works with UDP down.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Part 1: the text of the scripted run and `OutboundSinkBytes.txt` did not change by one character.
- [ ] Part 1: `MonsterSpawnService` is gone; no type touched under `World/Replication`, `World/Monsters` or in the files of the entity sink has more than 250 lines or seven constructor parameters.
- [ ] Part 1: `git grep -nE "Recipients\.(Add|AddRange)\(" -- server` finds the batch only.
- [ ] Part 2: `OutboundSinkBytes.txt` differs in the line of `EntitySpawn` only, by one byte; the text of the scripted run differs by repeated rows, by the new field and by nothing else, and the pull request shows how that was checked.
- [ ] Part 2: ADR-169 is written, and the pull request gives the bytes per second and player that D6 adds, with 50 players together.
- [ ] `TickTimingReport` and `*WorldTick*`, base and branch on the same machine: the means are within the noise of three runs, allocated bytes per tick are not higher.
- [ ] Each test of task 3 was red on the base; the pull request says how each was seen red.
- [ ] The pull request shows types and lines before and after, the captures at full size, and what was not run. No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
# part 2 as well
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
CARBON_TICK_TIMING=1 dotnet test tests/Carbon.Host.Tests.slnx -c Release --filter "FullyQualifiedName~TickTimingReport"
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter "*WorldTick*" --job short
tools/ci/verify.sh --merge-master
```

## Out of scope

- `World/Construction` beyond callers, the radius of the view, chunk deltas, the forms and colours of shots, what a status does, the player's own status list, a tick in `EntitySpawn`. Faults you find: list them in the pull request, do not repair them.
