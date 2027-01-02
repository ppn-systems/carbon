# 493 — A way home that is tried again

> **Type:** fix
> **Scope:** server/application
> **Depends on:** none. Prompts 460 to 495 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `server/Carbon.Application/World/Arenas/**`
> - `server/Carbon.Application/World/WorldArenas.cs`
> - `server/Carbon.Application/World/Rift/Runs/RiftCensus.cs`
> - `server/Carbon.Application/World/Tower/TowerCensus.cs`
> - `tests/server/Carbon.Host.Tests/ArenaWayHome*Tests.cs`
> - `docs/execution/493-a-way-home-that-is-tried-again.md`

## Context

A player whose tower or rift run is over is taken home once. When that one trip fails they stand in an empty arena without a run card, and so without a Leave button, until they reconnect.

## Findings

- Verified: `ArenaWayHome.SendOut` adds the connection to `_sentOut` and returns false from then on, until `Forget`.
- Verified: `ArenaReturn.ReturnAsync` drops the `WorldTransferOutcome` of `TravelAsync`, and `ArenaWayHome.Dispatch` drops the task. Nothing is logged and nothing tries again.
- Verified: `TowerCensus.Take` and `RiftCensus.Take` call `SendOut` again for everyone who stands there without a run, so they are the natural retry.
- Verified: `RiftCensus.Take` restores the body whenever `SendOut` returns true, so a second true must do no harm.
- Suspected: a character whose record is held, or who is in another transfer, makes `TravelAsync` fail. Show one real cause in the PR.

## Tasks

1. When a trip home fails or throws and the player still stands in the arena world, the census sends them again, no more often than about once a second.
2. Log the failure with the connection and the status, once per trip and not per tick.
3. Tests: the first trip fails and a later census starts a second; a trip still on its way is never started twice; a player who left meanwhile is not sent; a trip that throws is tried again.

## Constraints

- `ArenaWayHome` is used under the world lock and the trip ends outside it: hand the failure back to the tick, do not touch the sets from the continuation.
- The census runs in the tick: no allocation in steady state, no wall clock where the tick count serves.
- The guild war has its own way home and stays as it is.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] One failed trip home is followed by another without a reconnect, in the tower and in the rift.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release --filter "FullyQualifiedName~ArenaWayHome"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Why a trip fails, the rules of transfers, the guild war.
