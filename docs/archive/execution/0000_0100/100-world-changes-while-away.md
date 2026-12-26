# 100 — Show what changed while a player was away, and four small server faults

> **Type:** fix
> **Scope:** `server/world`, `client/networking`
> **Depends on:** 85 and 86
> **Declared paths:**
> - `server/Carbon.Application/World/**`, `server/Carbon.Handlers/Maps/**`, `server/Carbon.Host/**`
> - `engine/Carbon.Maps/**`, `contracts/Carbon.Contracts.Maps/WorldPortalTargets.cs`
> - `desktop/Carbon.Desktop.Networking/**`, `desktop/Carbon.Desktop.Abstractions/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tests/server/**`, `tests/desktop/**`, `tests/engine/Carbon.Maps.Tests/**`, `tests/shared/**`
> - `docs/building.md`, `docs/treasure.md`, `docs/villages-and-traders.md`, `docs/architecture.md` (only what a task makes untrue)

## Context

An audit read the features of the merged tree; a second reader confirmed these, by reading only. Reproduce each in a test first. Prompts 96 and 99 work in `server/` at the same time: keep edits narrow in `AuthoritativeWorld`.

## Findings

1. Verified: a change to a tile (wall, door, building site, tree, farm plot) goes only to players within 26 tiles of it (`AreaOfInterest`). `ChunkDeltaRequests` never asks again for a chunk that once had a delta. Whoever comes back sees walls that are gone, or walks into walls they cannot see, until they reconnect. A player who never left misses changes more than 26 tiles away in chunks they already hold.
2. Verified: `ChunkDeltaServer` sends nothing for a chunk whose delta has become empty, so asking again would not clear a demolished building. The client always sends `KnownRevision` 0.
3. Verified: the day counter starts at 1 with each server run, and `IBountyStore.DeleteBeforeDayAsync` has no caller. When a day number comes round again, the turns and contracts of the earlier run are back, up to "0 turns left".
4. Verified: `TradeService` sends the stock again after `PricesChanged`, not after `SoldOut`. The buyer keeps the old stock, and each further press fails.
5. Verified: `WorldFastTravelRouter` answers `PortalInteract` for `waystone:home` with a free journey home from anywhere. Only a modified client sends it.
6. Verified: a treasure map used outside the Overworld starts the cooldown and says nothing.

## Tasks

1. Whoever holds a chunk has its present state: each later change arrives live as far as the server serves deltas, and a chunk asked for again after a return brings what changed, also when nothing is left of the delta. Farm plots and building sites count too.
2. A chunk that did not change while the player was away costs no delta and no rebuild on the client.
3. A new server run starts with no bounty turns or contracts of an earlier one.
4. A sold-out refusal brings the new stock, and the cart follows it.
5. `PortalInteract` moves a player only through a portal or waystone they stand at.
6. A treasure map used in another world says that it works in the Overworld only. It starts no cooldown.

## Constraints

- No wire change: a new packet, field or opcode needs an ADR and is a blocker issue.
- A tile change costs no more per player than today, and the tick allocates nothing new.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A test with a server world and a client chunk world: A loads a chunk with a wall, a door, a tree and a plot, walks 100 tiles away, B changes all four, A returns and sees what the server has. Again with everything demolished, and with A standing 40 tiles off in the same ring.
- [ ] A test shows task 2 by counting deltas and rebuilds.
- [ ] Tasks 3 to 6 each have a test that fails without its change.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Saving the world clock, so that days go on after a restart.
- How rows are saved: prompt 99.
