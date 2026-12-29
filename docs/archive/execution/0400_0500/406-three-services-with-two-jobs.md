# 406 — Split the arena grounds, the party service and the chunk server where they already part

> **Type:** refactor
> **Scope:** `server/application`
> **Depends on:** none; 405 runs in parallel and also removes lines of `ConstructorSizeAllowlist.txt`
> **Declared paths:**
> - `server/`
> - `engine/Carbon.Creatures/Scaling/`
> - `tests/server/Carbon.Host.Tests/`
> - `tests/shared/`
> - `tests/engine/Carbon.Creatures.Tests/`
> - `tests/architecture/Carbon.Architecture.Tests/ConstructorSizeAllowlist.txt`
> - `docs/execution/406-three-services-with-two-jobs.md`
> - `docs/archive/execution/0400_0500/`

## Context

Three classes on the list of oversized classes hold two jobs that share no field. Each split is its own commit.

## Findings

- Verified: `ArenaGrounds` queues moves home and saves of progress (`SetReturnCallback`, `SendOut`, `Forget`, `RequestProgressSave`, `SwapLocked`, `Dispatch`) with fields that no constructor parameter fills, and apart from that raises and sweeps monsters (`ClearSquare`, `SpawnMonster`, `BossTile`). `BindSpawned` only forwards. `StatsAt` is a pure rule over the stat curves.
- Verified: in `PartyService` only `Ping` uses the sink, the block list, the world lookup and the clock; the other requests use the inviter, the membership and the messages. `IPartyService` is implemented by `PartyService` and by test doubles.
- Verified: `ChunkDeltaServer` takes twelve parameters: it serves changes, decides whether a chunk may be asked for (`IsChunkInRequestReachLocked`) and logs refusals at a bounded rate (`NoteRefusedChunkRequestLocked`).
- Suspected: `PlotChunkState` writes the reach rule a second time. Compare the two before you join them.

## Tasks

1. Split `ArenaGrounds` into the way home and the monsters of an arena; put the stats of an arena monster beside the scaling rules in `engine/Carbon.Creatures`.
2. Give pings their own class and port, which the packet handler asks directly.
3. Take the reach rule and the refusal log out of `ChunkDeltaServer`; the plots ask the same rule if it is the same.
4. Remove the three names from `ConstructorSizeAllowlist.txt`.

## Constraints

- No player sees a difference: no number, packet, save, key or message changes. Where no test holds the behaviour you move, write one first and see it pass on the old code.
- At most seven constructor parameters, no partial file as a split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.
- The gate of the parties is not held while a world or the block list is asked, as today.
- A queued move home that is dispatched under the world lock is the plausible wrong result.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `ArenaGrounds`, `PartyService` and `ChunkDeltaServer` are off `ConstructorSizeAllowlist.txt`, and no name was added.
- [ ] `PartyPingTests`, `PartyTests`, `PartyAllocationTests`, `PartyMessageOrderTests`, `ArenaBossTests`, `ChunkRequestReachTests` and `ChunkDeltaBootTests` pass with no changed expectation.
- [ ] A test shows that a player sent out twice is moved once, and can be sent out again after arriving.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `CombatService` (prompt 405), `WorldPersistenceFlusher`, the other names on the list.
- Reach, scaling and party numbers.
- Faults you find on the way: list them in the pull request, do not repair them.
