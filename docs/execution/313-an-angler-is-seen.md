# 313 — An angler is seen

> **Type:** feat
> **Scope:** contracts, server, desktop
> **Depends on:** 293, 294, 309 (they change the files that draw and hold the others; after 309 the packets are taken by its feature classes)
> **ADR:** ADR-153 (others see a cast), written with this prompt, Accepted by delegation of the owner; it adds to ADR-083 D2 and D8 and stands beside ADR-135
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/ItemOpCode.cs`, `contracts/Carbon.Contracts.Items/SeenCast.cs` (new), `contracts/Carbon.Contracts.Items/S2C/AnglerSeen.cs` (new)
> - `server/Carbon.Application/World/Fishing/**`
> - `server/Carbon.Application/World/Acts/PlayerActs.cs`, `server/Carbon.Application/World/Replication/**`
> - `server/Carbon.Application/World/Players/LingerExit.cs` (165 renames it to `LingerDetach.cs`)
> - `server/Carbon.Abstractions/World/Sinks/IPlayerStateSink.cs`, `server/Carbon.Host/Networking/WorldOutboundSink.PlayerState.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/{RemoteEntitySession,RemoteEntityState,EntitySnapshotApplier}.cs`, `desktop/Carbon.Desktop.Abstractions/World/RemoteEntityView.cs` and one new file beside it
> - `desktop/Carbon.Desktop.Rendering/World/Fishing/**`, `desktop/Carbon.Desktop.Rendering/World/Actors/{LocalActorPresenter,RemoteActorPresenter}.cs`
> - `tests/contracts/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/Carbon.ScreenshotTool/Fishing*.cs`, `tools/screenshots/{companion.sh,capture_test.sh,scenarios.txt,README.md}`
> - `docs/adr/ADR-153-*.md`, `docs/adr/ADR-083-fishing.md` (the pointer), `docs/fishing.md`, `docs/screenshots/313-*/**`
> - Caller edits only: `server/Carbon.Application/World/AuthoritativeWorld.cs` (composition; `server/Carbon.Application/World/Hosting/Composition/**` once 165 has moved it), `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer.Collection.cs` (who is in view), `desktop/Carbon.Desktop.Rendering/World/Actors/WorldActorRenderer.cs`, `desktop/Carbon.Desktop.Rendering/Overlays/NameplateLayout.cs`

## Context

An angler fishes alone. `FishingStatus` (`0x40FC`) goes to the owner of the cast and to nobody else, and `PlayerActTable` gives `FishingCast` and `FishingReel` no act, so another player sees a figure that stands still with a rod on the shoulder. Read in the code:

- **Server.** `FishingLines` starts a line, signals the bite, lets the window run out, breaks the line, and `EndLocked` calls itself the one way a line ends. It has seven constructor parameters. `FishingStatuses` queues the message for the angler. The result says `Missed` both for a reel before the bite and for one that came too late; only the phase before tells them apart, and `EndLocked` has it in hand.
- **One line ends without `EndLocked`.** `LingerExit.Detach` (somebody quits in a fight, ADR-124; the character stays 10 seconds) sets `state.Fishing = default`. Nobody notices today. Once others see the line, it would hang there until the character goes.
- **Who sees whom.** `AoiReplicator.CollectKnowers` names the connections an entity was spawned for. `PlayerActs` takes the player out of that list and writes the rest into the recipients of the tick. A late arrival comes through `_entered` in `ReplicateTo`. The step `fishing` runs before `player-observation`, and the spawns of a tick are sent before all else, so whoever enters in a tick is not among the knowers of an event of that tick, and what is staged for them arrives after the spawn.
- **The snapshot.** `EntityDeltaBatch` goes as a datagram when it can, and every column is paid by every entity in it. `ActorVisualEffectMask` has bits 12 to 15 free, but a bit does not say where the float lies, and two results in a row look the same.
- **Client.** `FishingLog`, `FishingChoreography` and `FishingPresenter` know one line, the own one; 294 rebuilds them into a pure story of a cast (phase before, phase now, age, motion options) with one class each for pose, float, line, water and catch. `LocalActorPresenter` lets a cast replace clip, facing, rod angle, rest and swing. `RemoteActorPresenter` does none of it.
- **A cast is longer than the margin.** `WorldSceneRenderer.Collection` drops another player 64 units outside the view. A cast reaches 6 tiles, 192 units.
- `0x40FD` is the next free number of the fishing band (`0x40F8` to `0x40FF`): `0x40F8`, `0x40F9` and `0x40FC` are taken. Check it again before the first commit.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one reliable packet.** `AnglerSeen` (S2C, `0x40FD`, on the stream): `NetworkId` (`ulong`), `Cast` (`SeenCast`), `TileX`, `TileY` (`int`), `ItemId` (`ushort`), 19 bytes. `SeenCast` (`byte`): `None` 0, `Thrown` 1, `Lying` 2, `Landed` 3, `Empty` 4, `GotAway` 5, `CalledOff` 6. No column in the snapshot, no bit in the mask, no change of `EntitySpawn`. The protocol version stays (ADR-073).
- **D2, a bite is never told.** No message, no field and no change of another message says to others that a fish has bitten while the angler can still reel: whoever sees it could strike in that very moment and take the fish. They learn of it with its end, from `Landed` or `GotAway`, and their client plays it then. `CalledOff` says the same whether a fish was on the hook or not. `ItemId` is 0 except with `Landed`.
- **D3, who hears what of a line stands in one class.** It is told that a line was thrown, that a fish bit, and how a line ended with the phase before, and stages the angler's own status (the same messages in the same order as today) and what the others see. It takes the place of `FishingStatuses`, so that `FishingLines` keeps seven parameters. What the others are told of an end is a pure function of the phase before and the result, tested as a table.
- **D4, the others of a player** (those who know them, without themselves, written into the recipients of the tick) are found by one class of `World/Replication`. `PlayerActs` and D3 ask it; the copy in `PlayerActs` goes. It asks the `SpatialAoiTracker`, which the composition makes and hands to the replicator too; so D5 closes no ring between the two. With nobody near, nothing is staged.
- **D5, late arrivals.** When a player enters somebody's view with a line out, that observer alone gets `Lying` with the tile, staged with the spawn. The step `fishing` has run by then, so a line that ended in this tick is not told. The replicator only says who entered whose view; it does not know what fishing is. Whoever leaves the view needs no message: the line goes with the entity.
- **D6, a line needs somebody there to hold it.** A lingering character cannot hold a line, as a dead one cannot (`state.IsLingering` beside `state.IsDead`): the next step ends it as `Cancelled` through `EndLocked`, and the assignment in `LingerExit` goes. The angler's own message then goes to a connection that is gone, and nothing is sent.
- **D7, the client keeps a cast with the entity**: what was last told, the tile, the fish and its age, advanced with the entity's other clocks and held in the view as one value of its own type. A spawn that is sent again keeps it, `Lying` for a tile whose line is already out restarts nothing, and an unknown number or an unknown entity is ignored.
- **D8, a pure function turns it into 294's story**, from (cast, age) alone, without a memory per player:
  - `Thrown` throws, then waits; `Lying` waits from the first frame, no throw and no landing ring;
  - `Landed` and `GotAway` begin with a bite of 0.5 s (float under, line taut, rod bent), then go on as for the angler: the lift and the held fish, or the snap;
  - `Empty` and `CalledOff` begin at once; `Thrown` replaces whatever still plays.
- **D9, one painter.** The same classes draw both; none asks whose line it is. What a cast does to the figure (clip, facing, rod angle, neither rest nor swing) stands once and both presenters take it from there. If a painter of 294 reads the own session, give it the value it needs. The rod comes from what the others already know, the item in the hand.
- **D10, what stays the angler's own**: the mark over the float, the plate with the name of the catch, every sound and every notice. A mark or a splash beside one's own float would be read as one's own bite. The held fish is shown to all, and the name over the head and the fish do not cover each other.
- **D11, a line across the edge of the screen.** Another player is drawn when they or the float of their line are in view.
- **D12, calm and cheap.** Reduce Motion, Reduce Flashes and Low hold for others as for oneself (294 D11). Eight anglers in view cost 0 bytes a frame and no draw call of their own; a cast costs each onlooker two messages.

## Tasks

1. ADR-153, in the form and language of ADR-135, with the alternatives: a bit and columns in the snapshot, the tile in `EntitySpawn`, telling the bite late, sending `FishingStatus` to all.
2. Before any change, record today, and keep it as a test: two players in view of each other, a cast that is caught, reeled early, let go, broken by a hit and by walking; written down is every message to each connection. The angler's part must not change; the other's part is where the new lines appear. The recordings of `TreasureAndCatchRecordingTests` may gain `AnglerSeen` lines where a second player stands near, and nothing else.
3. The other tests, red first where they name a fault:
   - AnglerSeen_RoundTrips
   - Onlookers_AreToldTheThrowAndTheEnd_AndTheAnglerIsNot
   - NothingSentToAnOnlooker_DiffersBetweenAWaitAndABite (same scene, compared tick by tick up to the end)
   - TheFishIsNamedToOthers_OnlyOnceItIsLanded
   - WhoeverArrivesLate_SeesTheLineLying_AfterTheSpawn (walking in, joining, and a line that ended in the same tick)
   - AQuitterInAFight_LeavesNoLineBehind
   - EveryEnd_LooksLikeWhatItWas (the table of D3), ASeenCast_PlaysItsBiteFirst (the table of D8)
   - ASpawnSentAgain_KeepsTheLine
   - AnAnglerOutsideTheView_IsDrawnWhileTheFloatIsInIt
   - EightAnglers_AllocateNothingInAFrame, and the same in a tick, as `StepFixedTick_WithWaitingFishers_StaysWithinTheTickAllocationBudget` does for the angler
4. The decisions, one per commit: D4 alone first, then D3 with D6, the packet with sender and receiver, D5, then the drawing. Each deletes what it replaces.
5. Captures: `CARBON_COMPANION_FISHING=<plan>` logs in a second client that fishes beside the player, over and over until the capture is taken: a row in `companion.sh` that gives it `CARBON_CAPTURE_FISHING`, and its case in `capture_test.sh`. New scenarios `others_fish_wait`, `others_fish_catch`, `others_fish_got_away` and `others_fish_late` (the player arrives when the line lies), day, 1280x720, Vietnamese client; and a row "as others see it" on the film page `fishing`. Look at them at full size and go on until they are right.
6. `docs/fishing.md`: the sentence that only one's own line is known to the client goes; in its place what others are told, and why not the bite. `tools/screenshots/README.md` names the new variable.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. No constructor over seven parameters, and none that has more today grows.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no way back for an older client or server.
- The angler's own messages, odds, times and picture stay as they are. The wire changes by D1 only, the stored form not at all.
- No allocation on the tick or in a frame in steady state. The world's lock is held where it is held today; say so where a class expects it.
- Zero warnings, no suppression, no new package or project.
- `AuthoritativeWorld.cs` and `scenarios.txt` are changed by other work at the same time: touch only the lines you need, and take the newer line in a merge.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not; ADR-153 says what holds.
- [ ] The tests of task 3 pass; the one on the quitter failed with the assignment in `LingerExit` left in place.
- [ ] The angler's part of the recording of task 2 is the same on the base and on the branch.
- [ ] `git grep -n "Fishing = default" -- server` finds only `FishingLines`, and `git grep -n "class FishingStatuses" -- server` finds nothing (the list of that name in `OutboundBatch` stays).
- [ ] `git grep -ni "collectKnowers" -- server/Carbon.Application/World/Acts` finds nothing.
- [ ] The pull request shows the captures of task 5, the frame figures (`CARBON_FRAME_STATS`) of a scene with another angler on base and branch, and what was not run.
- [ ] No existing assertion got weaker; the changed recordings are listed. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/capture.sh --self-test
tools/ci/verify.sh --merge-master
```

## Out of scope

- The look of a cast itself, its times and pictures (294), the water and the shape of the bite mark (279).
- Sounds of others who fish, a notice or chat line about a catch, a fish shown larger or by rank.
- Odds, times, rods, fish, `fishing.json`; what may break a cast besides D6.
- Other states of others that are not told today (resting, eating). Faults you find: list them in the pull request, do not repair them.
