# 418 — Split the server classes that take too much

> **Type:** refactor
> **Scope:** `server/application`, `server/host`
> **Depends on:** 409 (merged). Prompts 414 and 415 change `server/` too; whoever comes second merges `master`
> **Declared paths:**
> - `server/Carbon.Application/`
> - `server/Carbon.Host/`
> - `tests/server/`
> - `tests/architecture/Carbon.Architecture.Tests/ConstructorSizeAllowlist.txt`: only shorter
> - `tests/`, `tools/`: only `using` lines, names and constructor calls that a split forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/418-server-classes-with-one-job.md`, `docs/archive/execution/0400_0500/`

## Context

`ConstructorSizeTests` lets a class of `engine/` and `server/` take at most seven constructor parameters, because one that takes more does more than one job. `ConstructorSizeAllowlist.txt` still holds the classes that were over when the rule came. This prompt splits those of the server.

## Findings

- Verified: 28 of the 38 entries are of the server. 22 of them are in scope, with their number of parameters:
  - Chat, party, social: `ChatRouter` 9, `PartyInviter` 8, `SocialParts` 14.
  - Pets, mounts, fishing: `PetStep` 8, `PetTaming` 10, `TameSearch` 8, `MountService` 9, `CatchBag` 8.
  - Trade, duels, quests, progression: `PlayerTradeService` 8, `DuelService` 8, `WanderingTraderService` 10, `QuestRequests` 8, `AttributeReset` 10, `ShrineService` 10.
  - World and host: `WorldAdminNavigationService` 9, `WorldDebugStaging` 12, `WorldReload` 12, `WorldPersistenceFlusher` 10, `DepartureCleanup` 8, `WorldTickRunner` 8.
  - Outposts: `OutpostGarrisons` 8, `OutpostSpoils` 10.
- Verified: `CatchBag`, `OutpostGarrisons` and `ShrineService` each take a clock and the tick rate apart; `OutpostSpoils` and `ShrineService` take `IWorldClock` and `TimeProvider` side by side.
- Suspected: `PlayerTradeService` and `DuelService` take nearly the same roles (players, clock, table, requests, window or ending, invitations, announcer), so what one split finds may fit the other.

## Tasks

1. For each class name its jobs, and move a whole job with the state it alone uses into a class of its own. Remove the entry in the same commit. One class, or one group with the same cause, per commit.
2. Where values always travel together and mean one thing, let one small type carry them, and use it everywhere they travel together in the class's area.
3. Take the two classes of the outposts last.

## Constraints

- The plausible wrong result: a bag of services (`FooDependencies`, `FooServices`, `FooContext`) that only moves the parameters elsewhere. A new type has behaviour, or carries values that mean one thing together. A partial file, a property set after construction, a service locator and a record made to escape the count are no split.
- Another: a different order. The order of steps in the tick, of locks, of saves and of messages, and the number and order of draws from random streams stay. Where no test holds an order that a split could change, write one first and see it pass on the old code.
- No forwarding class: when a job moves, its callers call the new class.
- No allocation is added on the tick or packet paths.
- The areas stay without pairs (`AreaDependencyTests`), and `World/Core` takes only what ADR-215 allows.
- An entry whose split would be artificial stays in the list, and the pull request says why. That is a good result; a poor split is not.
- `QuestStoredBest`, `SaveSoon`, `HuntFlush`, `OutpostRaising`, `SeaGuardRaising`, `SqlAuctionStore`, `InventoryHandlers` and `GuildWarHandlers` belong to prompt 415: change only names there.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each of the 22 classes is off the list, or the pull request gives the reason it stays.
- [ ] No new class of the server is over the limit, and the list has no new entry.
- [ ] The pull request names for each class the jobs it had and where each went.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Accounts, passwords, sign-in and permissions: `AccountRegistration`, `AccountSignIn`, `PasswordChangeService`, `SignInHandlers`, `ModerationCommands`, `BuiltInSlashCommand`.
- The ten entries of `engine/`.
- Faults you find on the way: list them in the pull request, do not repair them.
