# 108 — Bounties, the event boss, summons and the night keep their state

> **Type:** fix
> **Scope:** `server/world`, `contracts/maps`, `client/networking`
> **Depends on:** 95 and 96
> **Declared paths:**
> - `docs/adr/ADR-117-*.md` (committed with this prompt)
> - `contracts/Carbon.Contracts.Maps/S2C/WorldEnvironmentSync.cs`, `tests/contracts/**`
> - `server/Carbon.Application/World/**`, `server/Carbon.Abstractions/World/**`, `server/Carbon.Handlers/Maps/MapHandlers.cs`, `server/Carbon.Host/**`
> - `engine/Carbon.Creatures/**`, `engine/Carbon.Primitives/**`, `engine/Carbon.Simulation/**`, `tests/engine/**`
> - `desktop/Carbon.Desktop.Networking/**`, `desktop/Carbon.Desktop.Abstractions/World/Farming/**`, `tests/desktop/**`
> - `tests/server/**`, `tests/shared/**`, `tests/architecture/**` (`GameplayEntropyGuardTests` only)
> - `docs/farming.md`, `docs/world-boss.md`, `docs/architecture.md` (only what a task makes untrue)

## Context

A fourth audit read creatures, events and contracts; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Prompts 99 (order of saves, `WorldDirectory` and `TryEnterWorld`), 100 (it calls the bounty day purge at start), 103 (what a claim and the event boss pay), 104 (admin commands) and 106 (stats) work in the same folder: keep edits narrow in the types you share.

## Findings

1. Verified: bounty progress stays in `WorldBountyCoordinator` until the save every 10 s. `WorldDirectory` lets a traveller enter the target world, which reads the rows, before `FlushTransferredPlayerAsync` of the source writes them. A contract finished just before a portal is unfinished in the new world, and the next kill there is written over the right count.
2. Verified: `OnPlayerRemovedLocked` keeps a state that is not saved yet, and `DrainDirtyLocked` clears its marks without dropping it. When the regular save runs at the moment of the journey, the old world keeps the state and trusts it when the character is back the same day. A contract claimed elsewhere can then be claimed again.
3. Verified: `WorldBossService.HoldWorldBossLocked` raises the maximum health as fighters join and marks only `Health`. No message brings the new maximum to players who already see the boss. With ten fighters their bar stays full until 16 % is left, and the text shows more than the maximum.
4. Verified: `MonsterSpawnService` creates the minions that a monster calls directly. `MonsterSpawnerSystem.ReapDeadAndDistant` knows only its own spawns, so these stay in the world and are simulated until the server stops.
5. Verified: `WorldEnvironmentState.StepLunarEvents` rolls Blood Moon nights from the public world seed, against ADR-026 and core rule 8. A client can compute them, and because days start at 1 with each run, every run has the same ones. `GameplayEntropyGuardTests` does not know this call.
6. Verified: `WeatherService.LandStrikeLocked` removes a monster that lightning kills. `TreasureService` takes a guard that is gone for a fight that was left: all other guards vanish, and the player has to dig again.
7. Verified: `/weather` changes what players see, not the plots (`docs/farming.md`). The client waters its plots by the weather it sees, so under `/weather rain` a crop looks ripe and the server refuses the harvest.

## Tasks

1. The world a traveller enters has the bounty state of the world they left, also while a save runs or fails, and also when the journey fails and they stay.
2. A world keeps no bounty state of a character that is not in it. A contract pays once.
3. Everybody who sees the boss has its present maximum as soon as it rises. `EntityEquipmentChanged` already carries one; a target lock and the boss's look stay.
4. Called minions leave as other monsters do when nobody is near. They count for no cell's limit, and monsters placed by an operator stay.
5. Blood Moon nights come from the server's secret and differ between two runs. The guard test knows the call.
6. Lightning leaves a treasure guard at least 1 health, as it does a player.
7. ADR-117: the client counts its plots by the schedule and shows the weather as today.

## Constraints

- No other packet, no schema and no config change. `WireProtocol.Version` stays 1.
- The tick allocates nothing new.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of tasks 1 and 2 uses two worlds and a store that can be held and can fail: a kill, a journey, a kill, a claim, the way back and a second claim. The board shows the right count each time and gold comes once.
- [ ] The test of task 3 has a client that saw the boss before the second fighter came.
- [ ] The test of task 4 counts entities after the players left, for a summoner that lives and one that is gone.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Saving the world clock.
- What a contract or the event boss pays: prompt 103.
