# 71 — Pay world boss claims in other worlds and keep farm plots whole

> **Type:** fix
> **Scope:** `server/world`
> **Depends on:** none; 70 and 72 to 78 run in parallel
> **Declared paths:**
> - `server/Carbon.Application/World/AuthoritativeWorld.WorldBoss.cs`, `server/Carbon.Application/World/WorldBoss/**`, `server/Carbon.Application/World/WorldDirectory*.cs`
> - `server/Carbon.Application/World/AuthoritativeWorld.Farming.cs`, `server/Carbon.Application/World/Farming/**`
> - `server/Carbon.Application/World/AuthoritativeWorld.Defence.cs`, `server/Carbon.Application/World/Defence/**`
> - `server/Carbon.Application/World/AuthoritativeWorld.cs`, `server/Carbon.Application/World/AuthoritativeWorld.TickAndAoi.cs`, `server/Carbon.Application/World/Persistence/**`
> - `server/Carbon.Infrastructure/Persistence/**` (farm plots only)
> - `docs/world-boss.md`, `docs/farming.md`, `docs/base-defence.md`
> - `tests/**`

## Context

Three known defects. ADR-102 D6 decides who is paid by the world boss. ADR-113 decides what happens to farm plots broken in a defence battle; read it first.

## Findings

- Verified: `PayWorldBossClaimsLocked` looks for the player in the Overworld only and drops the claim after `offlineClaimSeconds` (300). A qualified player who is online in Skyhaven or the caverns for longer loses the reward.
- Verified: `ReconcilePlotLocked` removes a plot when neither structure nor building site stands on the tile. `DefenceGrounds` keeps a ruin there until the battle ends, and `RestoreRuinLocked` puts the structure back, empty. A plot in ruins is not counted by `FarmPlotBook.CountOf`, so the owner can pass 64.
- Verified: `SaveTransferredCharacterAsync` throws when `SaveRowsGatedAsync` reports a failure. Suspected: the caller then saves the character alone, so the bag can reach the database before the plot it was harvested from; a crash in between duplicates the crop. Find the retry path.

## Tasks

1. A qualified player who is online in any world is paid once per turn: within a few seconds in Skyhaven, the Overworld or the caverns, and after leaving when in the tower, a rift or the war field. The five minutes count only while the character is offline.
2. ADR-113 D1 to D5 hold, also when the server stops in the middle of a battle.
3. After a failed transfer save, the character is never saved ahead of the plots it changed. The retry saves both, or neither.
4. Tests for each: a claim paid in another world, held in the tower, expired only offline, and never twice when the player changes world in the paying tick; a planted plot through a battle won, lost and cut by a restart, the count of 64 with ruins, a tile taken meanwhile; the failed transfer save followed by a crash and by a successful retry.

## Constraints

- No migration and no change to `ChunkDelta`.
- Lock order: two worlds are never locked at once. Wrong result: the Overworld calling into another world while it holds its own gate.
- Prompt 74 also edits `AuthoritativeWorld.TickAndAoi.cs` (replication); keep edits there to the save path.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and the PR says which was seen failing without the change.
- [ ] The three documents describe the behaviour.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Pet bites as blows toward the boss (ADR-104 decides them).
- Extracting classes from `AuthoritativeWorld`.
