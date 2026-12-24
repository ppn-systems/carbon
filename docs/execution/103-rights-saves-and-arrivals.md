# 103 — Rights, guild saves, arrival points and rewards hold in every world

> **Type:** fix
> **Scope:** `server/world`, `server/social`
> **Depends on:** 95 and 96
> **Declared paths:**
> - `server/Carbon.Application/World/**`, `server/Carbon.Application/Social/**`, `server/Carbon.Host/**`
> - `engine/Carbon.Maps/Building/**`, `engine/Carbon.Maps/Caverns/**`, `engine/Carbon.Simulation/World/**`, `tests/engine/**`
> - `tests/server/**`, `tests/shared/**`
> - `docs/building.md`, `docs/base-defence.md`, `docs/rifts.md`, `docs/social.md`, `docs/persistence.md`, `docs/world-boss.md`, `docs/architecture.md` (only what a task makes untrue)

## Context

A third audit read what the first two left out; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Three prompts work in the same folders: 99 (order of saves; it changes `TryEnterWorld` in `WorldDirectory` and `AuthoritativeWorld`, and `WorldPersistenceFlusher`), 100 (chunk deltas) and 104 (admin commands). Keep edits narrow in the types they share.

## Findings

1. Verified: every world has its own `BuildPermissionTable`; `BuildPermissionBook.UpdateLocked` changes the one of the world the owner stands in. All load the same rows at start. After `/untrust` in Skyhaven the former friend still opens the owner's chests in the Overworld until the next restart. `/trust` typed there does nothing at home.
2. Verified: `WorldPersistenceFlusher.SaveAsync` goes on after a permission write that failed, and `CompleteLocked` puts the failed one behind newer ones. A failed grant is then written after the revoke that followed it.
3. Verified: `SocialState.DrainSavesAsync` takes a save out of the queue before it ran. One failed write loses a guild, a deleted guild or a removed friend at the next start, with a log line only. Nothing calls `SocialService.FlushAsync`, so the queue is not emptied at shutdown.
4. Verified: placement knows what stands on a tile now, and `IReservedGround` knows only the event boss. Players can wall in the places where everybody arrives: the Overworld's spawn (new characters, every death), the tile in front of a cave mouth and the one under a cave ladder. A newcomer carries nothing that breaks stone.
5. Verified: a character that logged out dead in the caverns enters there again and rises at the cave nearest the origin. ADR-031 D6 and ADR-076 D5 say the sanctuary. A rift is a `Dungeon` too, and its fallen members do return to their run (`docs/rifts.md`).
6. Verified: `WorldBountyCoordinator` and `BaseDefenceService` (the horn a restart gives back) use `InventoryContainer.TryAdd`, which also fills helmet, armour and accessory slots. The Lucky Wheel then counts no ticket.
7. Verified: bounty tickets without room go through `SpawnGroundLootLocked`, which has no owner. The next player takes them.
8. Verified: `MonsterRewardService` returns before the codex, the boss achievements and the bounty for the event boss, and `WorldBossService` counts only the kill and the quest.
9. Verified: `RiftService.CompleteRiftLocked` skips a member whose connection is down when the boss falls, though they have 60 seconds to come back. They get neither the tier nor the gold; `docs/rifts.md` promises both to every member still in the run.
10. Verified: `WorldSimulation.Tick` publishes `TriggerOverlapEvent`, and the server never clears it. The buffer grows while anything stands on a dead player.

## Tasks

1. A right given or taken counts at once in every world. The next start reads the owner's last word, also when a write failed in between.
2. A failed social save is tried again, in order, in the regular flush and at shutdown. One that can never succeed is dropped after a few tries with an error in the log and does not hold up the others.
3. Nobody can place anything within 10 tiles of the Overworld's spawn tile, or within 3 tiles of the arrival tile at a cave mouth or ladder. The answer is the one for the ground of the event boss. What already stands there stays and can be taken down. A local world for one player has no closed ground.
4. A character that logged out dead in the caverns enters the default world at the sanctuary. A fallen rift member returns as today.
5. Tickets and the horn go into bag slots only. Tickets without room lie there for their owner; the horn stays owed.
6. The event boss counts as its kind for codex, achievements and a contract that names it, once for each player who is paid a share.
7. A rift member inside the 60 seconds gets the tier when the boss falls, and the gold when they come back while the server still runs. The daily limit holds.
8. The trigger events of a tick are gone after it.

## Constraints

- No packet, schema or config change.
- The rights table is read under several world locks at once: it must be safe for that, and reading it allocates nothing.
- Many tests build beside the spawn. They stay as they are: the server's composition gives a world its closed ground, and a world without it has none.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of task 1 has the owner in Skyhaven and the friend at a chest in the Overworld. Another lets the grant fail in the store, revokes, flushes twice and reads the rows.
- [ ] The test of task 2 fails the store once for a deleted guild, and for ever for another save.
- [ ] The test of task 3 tries the border tiles, a wide structure whose far edge reaches in, and a place just outside.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Which rows are saved together: prompt 99.
- Showing the closed ground on the client before a player tries to build.
