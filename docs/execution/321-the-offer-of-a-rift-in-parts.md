# 321 — The offer of a rift, in parts

> **Type:** refactor, with three small faults repaired
> **Scope:** server, engine (one rule)
> **Depends on:** 207 (on master)
> **ADR:** none (ADR-106, ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Rift/**` (not `RiftItemRewards.cs` and `RiftService.cs`: another branch changes them)
> - `server/Carbon.Application/World/Arenas/**`, `server/Carbon.Application/World/Tower/TowerEntryService.cs`
> - `server/Carbon.Application/World/WorldDirectory.cs`, `server/Carbon.Application/World/AuthoritativeWorldDependencies.cs` (one comment)
> - `server/Carbon.Application/World/Hosting/Composition/Rift*.cs`
> - `server/Carbon.Application/World/Hosting/WorldFeatures.cs`, `server/Carbon.Application/World/Hosting/Composition/WorldFeaturesAssembly.cs` (caller edits only: another branch changes them)
> - `engine/Carbon.Items/Rift/RiftRules.cs`, `tests/engine/Carbon.Items.Tests/**`
> - `tests/server/Carbon.Host.Tests/**` (`WorldSeams.cs` as a caller edit only)
> - `docs/rifts.md`

## Context

Prompt 207 took the run of a rift apart (`RiftRuns`, `RiftRun`, `RiftRunStep`, `RiftDepartures`, `RiftExits`, `RiftReports`). What comes before the run is still one class. `RiftOfferService` (649 lines, 14 constructor parameters) does all of this:

- takes the request: which action, in which world, beside the Keeper, with closed doors or not;
- opens an offer: leader, tier, companions, progress from the store, the two rules, the held pair;
- keeps the offers of all parties and the parties that are setting out, under a lock of its own;
- decides what an offer comes to. `RiftOffer` and `RiftCandidate` are bags of settable fields (`ConnectionId`, `AgreedOn`, `HasDeclined`, `LastSent`), so "four agreed, or everyone answered, or the time is up, and at least two agreed" is written partly in `AnswerRiftOffer`, partly in `Step`, and its lower limit again in `StartRiftAsync`;
- follows who is still there, one tick at a time;
- takes the members into the rift, one after the other, each with a save in between;
- tells: the status of an offer, its end, the chat lines.

Rules that stand more than once:

- "this member of the party is in Skyhaven on this connection" stands in `CollectRiftCandidates`, `Step` and `StartRiftAsync`, each a little different;
- "the tier is open to them" stands in `OpenRiftAsync` and `AnswerRiftOffer`; best tier, highest tier and rewards of the day are filled into a status in `QueryRift` and in `RiftOfferStatusLocked`;
- the offers count ticks of their own (`_riftTicks`, written outside the lock) and round seconds up by hand, though `ArenaTicks` does both for the rift world;
- the middle of an entry tile is computed in `StartRiftAsync` and in `RiftMemberStep`. The tower does it once, in `TowerRuns.TryTake`, and hands the place out with the reservation;
- `StartRiftAsync` and `TowerEntryService.EnterTowerAsync` both reserve, travel, ask "are they there?" and give the place back. They answer the question differently: the tower also counts a climber who did arrive although the journey threw, the rift does not. `ArenaReturn` is already the one way back for both; there is no such way in.

A rift has no key and no price. Nothing is taken from a player before, on or after the way in, so no bag or purse is part of this work. The held pair of rules is the only thing an offer leaves behind.

Three faults a player meets, found by reading:

1. **An offer that never closes on the screen.** In a party of two the second member declines. `AnswerRiftOffer` makes the reply first (`Phase` Offer), then cancels the offer, which sends `Ended`; the reply goes out last. The client's `RiftSession.Apply` takes the last word: the window shows an offer that no longer exists. Agree and Decline are then refused, and the answer to a `Query` (no phase) does not put an offer away either. The same happens to whoever answers last when every rift is in use, because `StartRiftAsync` sends `Full` before it first waits.
2. **The old party's offer hides the new one's.** `FindRiftOfferLocked` finds the first offer that lists the character. A member who leaves a party of three during its offer and joins another party is still listed in the old one. When the new leader opens a rift, that member's Agree finds the old offer and is refused until its thirty seconds are over.
3. **A closing server still sends a party in.** With closed doors Open and Agree are refused, but `Step` starts an offer whose time is up with two who agreed before.

`WorldJourneyRiftFaultTests` sets private fields of `RiftOfferService` by reflection.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, three points left from 207, in the first commit.** The comment of `AuthoritativeWorldDependencies.RiftStore` speaks of a `null` that is not possible any more: say what the store holds. `_ledger` is copied into three locals and handed through four private methods: use the field. `RiftAdmission.DebugRiftClearRooms` only forwards to `RiftWaves`: the composition hands `RiftWaves` out, `WorldDirectory.ApplyDebugOverrides` sets it there, and `RiftAdmission` no longer takes the waves. The override is applied at boot, before the first tick and the first player.
- **D2, an offer keeps its own rules**, as `RiftRun` does. `RiftOffer` stays on the server beside it, needs no world, lock, sender or store, and says in methods what can happen to it: agreed, declined, gone, back on another connection, time passes. It answers with a verdict: wait, start, or over and why. Nobody outside sets a field of it or of a candidate. The verdict stands once; answering and the tick both ask for it. What was last sent to a member belongs to the telling, not to the offer.
- **D3, the parts**, each a class named for its subject, in `World/Rift`:
  - the offers there are: one per party, which parties are setting out, the lock. The offer of a character is that of the party they are in now, if it lists them, never one that merely lists them (fault 2);
  - who of a party stands in Skyhaven on which connection, and whether they can be taken now. Each is one answer, for opening, tick and setting out alike; the tick, which holds the lock of the offers, asks only the first, because the second takes the lock of Skyhaven;
  - opening an offer;
  - setting out: who goes, the reserved zone, the journeys, the start of the run or its end;
  - telling: status, end, chat lines, and the player's own limits once for the bare answer and the offer.

  `RiftOfferService` takes the request, asks the parts in order and steps the offers. If you find a better cut, take it and say why; two duties in one class is not better.
- **D4, one way into an arena.** A class beside `ArenaReturn` takes a connection to a place in the arena world and answers whether they got there: the journey said so, or they stand there although it threw, which is logged. The tower and the rift both use it, and neither compares world ids after a journey any more. One member's failed journey does not keep the next from travelling. A rift member who arrived and lost the connection before the run started keeps the seat for the grace time, as today.
- **D5, rules get their one home.** The entry place of a member is given by `RiftRuns`, to the reservation and to `RiftMemberStep`. "This tier is open to someone with that best tier" is a method of `RiftRules`. The offers use `ArenaTicks` of the rift world; their own counter and the tick rate go. Show with a test that an offer still ends on the same tick.
- **D6, the reply speaks last, so it must be true** (fault 1). An answer that ends the offer is replied to with `Ended` and `Cancelled`, as the leader's Decline is today. An answer that sets the party out, the last Agree or the last Decline of three or more, is replied to with a plain `Ok` without a phase, as Leave is today; what follows is told by the rift. No answer that closed an offer carries `Phase` Offer. Packets and client stay as they are.
- **D7, closed doors end the offers that wait** (fault 3): on the next tick, as cancelled, with the line that already exists. A party already setting out goes on. `docs/rifts.md` says so in one sentence.
- **D10, who is gone has answered.** An asked member who left the party, left Skyhaven or lost the connection counts as one who declined, on the next tick, so that an offer starts as soon as everyone who can still answer has answered, as `docs/rifts.md` says. When the leader leaves the party, the offer is cancelled with the line that already exists. A test for each.
- **D8, narrow constructors**: at most seven parameters per class; the parts are put together in a class of `Hosting/Composition`, not in `WorldDirectory`. `FinishedParts_ShouldBeNamedOnlyByTheComposition` forbids the directory to name such a class, and the guard is not widened: `RiftParts` makes it in the rift world, `WorldFeatures` hands it out, and the directory gives it what comes from elsewhere (journeys, the desk and id of Skyhaven, doors). No new `Late<T>`; the roster and the notices, which come after the worlds are built, are each taken by as few parts as need them.
- **D9, nothing else a player sees or a store holds changes**: the order of the packets and lines, who is offered a rift, the draw and the held pair, the rows.

## Tasks

1. On the old code, before any change: a recorded run over the whole life of offers, for parties of two, three and five. It holds every action and every refusal of `RiftError` that can be reached; agree, decline and agree again; a member who dies, opens a trade, disconnects, comes back, leaves Skyhaven or leaves the party, each between offer and start; time up with one, two and three who agreed; a fifth member when four agreed; leader gone, party disbanded; all eight zones taken; a store that fails. Written down per step: replies, pushes and chat lines in the order they went out, the world everyone stands in, the held pair. It passes twice with the same text.
2. D1.
3. The three faults, each its own commit with a test that fails on the old code. The recorded texts, this one and that of `WorldMessageStreamTests`, change only in the lines D6, D7 and the lookup of D3 name; show that difference in the pull request. After this commit they do not change again.
4. D2 with table tests of the offer alone (as `RiftRunStageTests` does for the run): each thing that can happen × nobody, one, two, four agreed × time left or not.
5. D5, then D4 with tests: a journey that throws after the arrival, for the tower and for the second of three rift members.
6. D3 and D8, one part per commit, each deleting the old code. `WorldJourneyRiftFaultTests` loses its reflection and keeps its assertions.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No world's lock is taken and nobody travels while the lock of the offers is held; whether a character has a place in a run is asked before it. Say in each class which lock it expects.
- A tick without an offer costs one comparison under the lock, as today; the tick allocates nothing while an offer waits and nothing changes.
- No wire, schema or config change. `RiftKeeperDesk` keeps its check of the Keeper, unless `NpcReach.TryGetPerson` is on master when you start: then it uses that, as `TowerKeeperReach` does.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `World/Rift` has more than 200 lines or more than seven constructor parameters.
- [ ] `git grep -nE "DebugRiftClearRooms|_riftTicks" -- server tests` finds nothing.
- [ ] `RiftOffer` and `RiftCandidate` have no setter that another class can call.
- [ ] Nothing in `World/Rift` or `World/Tower` calls `TravelAsync`; the way in and the way back are in `World/Arenas`.
- [ ] A named test for each fault: the last Decline and the last Agree with all zones taken leave the client's last status at `Ended` or without a phase; a member who changed party can agree to the new offer at once; an offer with two who agreed does not start behind closed doors.
- [ ] The recorded run and `WorldMessageStreamTests` differ from today only in the lines task 3 names.
- [ ] No existing assertion got weaker.
- [ ] The pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The run itself, its rules, rewards and numbers; the Tower Keeper's desk and payments; the rift window and `RiftSession` of the client; a common offer class with the guild war, whose offers follow other rules. Other faults you find: list them in the pull request, do not repair them.
