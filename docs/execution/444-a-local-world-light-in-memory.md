# 444 — Keep the database of a local world small in memory

> **Type:** perf
> **Scope:** `server/persistence`
> **Depends on:** 443 (Nalix.Database 14.4.13)
> **Declared paths:**
> - `server/Carbon.Application/Data/CarbonDatabase.cs`
> - `server/Carbon.Application/Data/DatabaseMemory.cs`
> - `server/Carbon.Application/Data/DatabaseGuard.cs`
> - `server/Carbon.Application/Data/Tables/**`
> - `server/Carbon.Runtime/Composition/Steps/StoreStep.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `docs/technical/persistence.md`

## Context

The owner wants `Nalix.Database` to use its low-memory mode when the game runs its own local server: server and client then share one machine, often a modest one. A dedicated server keeps everything in memory as today.

The engine, the tables and the schema stay as ADR-218 decided; this only chooses options the engine has, so it needs no ADR. ADR-119 applies to old data.

## Findings

- Verified: a local world is a launch with `ServerLaunch.LocalWorld` set, and `StoreStep.OpenAsync` is the one place outside tests that opens a directory. `CarbonDatabase.OpenDirectory` sets the options for both kinds.
- Verified: all 29 tables are `Pinned`, the default: every row stays in memory for the whole run.
- Verified, from the source of `Nalix.Database`:
  - `[Table(EvictionPolicy = TableEvictionPolicy.Tiered)]` lets the pages of a table leave memory; `DatabaseOptions.TieredMemoryBudgetBytes` is the target over all tiered tables, and 0 evicts nothing by itself. The policy is part of the table, the budget belongs to the open database.
  - Every table with a row takes at least one page of `PageSlotCapacity` rows (1024), whatever it holds. A page is rented whole, so a wide row such as `Character` costs hundreds of kilobytes for one player. The smallest value is 64.
  - The budget does not go below `MinResidentPagesPerTieredTable` pages (2) per tiered table, and the documentation asks for a budget of many pages.
  - `OpenMvccSnapshot` holds all rows of all tables; `Read` does not.
- Verified: `ChunkDeltaStore.LoadAllAsync` reads all rows at the start and the world keeps its own copy, so the payloads stand in memory twice.
- Suspected: after a checkpoint a tiered table keeps its indexes on disk even with a budget of 0, and its pages are loaded on first use after an opening. Find out, since it would reach the dedicated server too.
- Suspected: no store is read on the world tick. Check every caller of `CarbonDatabase.Read`; a page that comes back from disk on the tick is a wrong result.

## Tasks

1. Measure first. Open a directory the way a local world does, with one account, three characters with full bags, and 5,000 chunk deltas of a real size (take the size from what the world writes). Record, after a full blocking collection, the managed heap and the bytes the database reports, before and after your change, with the same program. The world's own copy is not part of it.
2. Let whoever opens the database say which memory it wants, with a small type (`DatabaseMemory`: one value for a local world, one for a dedicated server) and not a bare `bool`. `StoreStep` chooses by `launch.LocalWorld`. Nobody has to set anything, and no setting is added to `server.ini`.
3. For a local world choose page size, budget and the least number of resident pages from the measurement, and say in the code why these values.
4. Make tiered only those tables that grow with the world or with time and are not read constantly. Small tables stay pinned. Give the list with the reason in the PR.
5. Tests: with the values of a local world, write more rows than the budget holds, and prove that the reported resident bytes stay near the target, that every row reads back right from an evicted page, after a clean close and after a stop without `Dispose`, and that an online backup taken in this state restores into an empty directory. Prove that `StoreStep` gives a local world the small memory and a dedicated server the full one.
6. Describe the two modes in `docs/technical/persistence.md`.

## Constraints

- Durability is the same: `FlushPerCommit`, the checkpoint on close and every 300 seconds, two snapshots, and verification of pages at the opening stay. Saving memory by losing a commit is the wrong result.
- A dedicated server must not become slower or read its disk in ordinary play. If the policy of the table alone changes it, and no option prevents that, open a `blocked` issue with the measurement.
- `tier_swap*.swp` files may appear next to the database. The guard, the backup, and deleting or copying a world must treat them rightly; show it. If code outside the declared paths must learn of them, that is a blocker.
- A world saved before this change opens, or the PR says plainly that it does not.
- No forced garbage collection in the server, and no change to GC settings.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR has a table with the heap and the database bytes before and after, for the local world and for the dedicated server, and the time the opening takes.
- [ ] The local world uses clearly less memory for its database; if the gain is under a third, the PR says what holds the rest.
- [ ] The tests of task 5 pass, and fail when the change is reverted.
- [ ] The dedicated server opens with the options it had before.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Memory outside the database: the world, network buffers, the client.
- Encryption, rescue opening and the buffered log.
- The schema version of Carbon.
