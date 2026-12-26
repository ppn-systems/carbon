# 170 — Journeys between worlds leave WorldDirectory

> **Type:** refactor
> **Scope:** `server`, `tests`
> **Depends on:** 159 (merged)
> **ADR:** none (amends ADR-111 D3 with a dated line, if 164 has not done it yet)
> **Declared paths:**
> - `server/Carbon.Application/World/WorldDirectory*.cs`
> - `server/Carbon.Application/World/WorldSessions.cs`
> - `server/Carbon.Application/World/WorldTransfers.cs`
> - `server/Carbon.Application/World/Hosting/IWorldJourneys.cs`
> - `server/Carbon.Application/World/Hosting/WorldJourney.cs`
> - `server/Carbon.Application/World/Hosting/WorldTransferPurpose.cs`
> - `server/Carbon.Application/World/FastTravel/**`
> - `server/Carbon.Application/World/Rift/RiftOfferService.cs`
> - `server/Carbon.Application/World/Tower/TowerEntryService.cs`
> - `server/Carbon.Application/World/Arenas/ArenaReturn.cs`
> - `server/Carbon.Application/World/War/GuildWarMoves.cs`
> - `tests/server/Carbon.Host.Tests/WorldJourney*.cs`
> - `tests/architecture/Carbon.Architecture.Tests/WorldDirectoryPartsTests.cs`

## Context

`WorldDirectory` builds, ticks, saves and stops the worlds, and besides that it is the place where every journey between worlds is written: portals, waystones, recall, operators, guild war, tower and rift, in ten partial files that share its fields and locks. The way back from an arena stands twice. When the target world throws while a player enters, the player has left the source world and stands nowhere.

This branch starts from master with the approved prompts 157 and 129 merged in; their squashes land while you work. Prompt 191 edits `World/Rift/**` and `World/WorldBoss/**`, 192 `World/Storage/**` and `World/Admin/**`, 137 the account (`AuthService`, sessions); prompt 164 starts later.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Tests first, in new files: a target world that refuses a player, one that throws while a player enters, two journeys of one player at the same time, an account expelled during a journey, and a party with one member offline.
- World/WorldSessions holds which connection is in which world, with the `_entry` lock: enter, leave, expel an account, whether an account is online, the pending snapshot of a character.
- World/WorldTransfers holds ExecuteWorldTransferAsync, the portal check and the two transfer records, and implements IWorldJourneys (World/Hosting). A WorldJourney names connection, target, place and one WorldTransferPurpose (Portal, Waystone, Recall, Operator, War, Tower, Rift) in place of the optional flags war, warMatchId, intoTower, intoRift, byOperator and refuseDead.
- Rift/RiftOfferService takes WorldDirectory.Rift.cs (628 lines) with its own `_riftGate`. Tower/TowerEntryService takes WorldDirectory.Tower.cs. Arenas/ArenaReturn is the one rule for coming back, which rift and tower hold twice today. War/GuildWarMoves takes the journeys of WorldDirectory.GuildWar.cs.
- These classes take IWorldJourneys and the services of the worlds they need, for example the RiftService of every rift world. They never take a world or the directory, so FeatureFolders_ShouldNotHoldTheWorld holds without an exception.
- Lock order: `_entry` first, then the lock of one world. No world is called while `_riftGate` is held.
- WorldDirectory keeps building, ticking, saving and stopping the worlds, and keeps its forwards until prompt 168. Its files .Rift, .Tower and .GuildWar go. A new guard WorldDirectoryPartsTests lists the files that remain, and the list only shrinks.
- Fault to fix in a commit of its own, with the test of the first decision: when the target world throws, the exception leaves ExecuteWorldTransferAsync after the player has left the source, without the way back that a refusal has, and the character write stays open.
- More faults in these files, each in a commit of its own with a test that failed before: `FlushWorldsAsync` throws before the achievements are saved when one world fails to save (save the achievements in any case, then report every failure); an exception in `StartRiftAsync` outside the try around each member is neither logged nor told to the party (log it, close the offer, free the reservation, send the end); build rights and the sprinkler refresh change off the tick, although core rule 8 says that world state changes only on the tick (queue both to the tick of each world).
- Three comments say something else than the code and are corrected or deleted: `AuthoritativeWorld.TickAndAoi.cs` (summary of `PreparePlayerForTickLocked`), `IWorldInventoryService.cs` and `IWorldCommandTarget.cs` (only if prompt 164 has not touched them yet).
- Prompt 164 starts while this one runs and owns `AuthoritativeWorld*.cs`; when a fault needs more than a line there, tell the coordinator with send_message and go on with another task until the answer comes.

## Tasks

1. The tests of the first decision, green on the old code except the one for the thrown entry, which is the fault.
2. `WorldSessions`, then `WorldTransfers` with `IWorldJourneys`.
3. Rift, tower, the way back, the war, one commit each.
4. The faults named under Decisions, each with its test.
5. The guard `WorldDirectoryPartsTests`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. RiftWorldTests, TowerWorldTests, PartyTests, GuildWarWorldTests, WaystoneTravelWorldTests, AuthoritativeWorldMultiplayerTests, and the text of the scripted run, which plays portal, cave, rift and tower journeys after prompt 159.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: AuthoritativeWorld*.cs, WorldCompositionTests.cs, Program.cs, every existing file in World/Rift, World/Tower, World/Arenas and World/War, and every existing test file: they belong to prompt 164, which runs beside this one.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
