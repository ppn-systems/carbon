# 206 — The bounty board and the world boss in parts with one job each

> **Type:** refactor
> **Scope:** server, engine, desktop
> **Depends on:** 165, 168, 171, 191, bag-told-by-one-class. The lines in the bounty windows after 178.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Application/World/Bounties/**`
> - `server/Carbon.Application/Bounties/**`
> - `server/Carbon.Application/World/WorldBoss/**`
> - `server/Carbon.Application/World/WorldComposition.cs`
> - `server/Carbon.Application/World/WorldFeatures.cs`
> - `server/Carbon.Application/World/WorldTickOrder.cs`
> - `server/Carbon.Application/World/SharedWorldState.cs`
> - `engine/Carbon.Economy/**`
> - `contracts/Carbon.Contracts.Items/BountyObjectiveKind.cs`
> - `contracts/Carbon.Contracts.Items/BountySlotState.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/**`
> - `desktop/Carbon.Desktop/Gameplay/**`
> - `tests/**`

## Context

`server/Carbon.Application/World/Bounties/WorldBountyCoordinator.cs` (955 lines) answers the board, counts kills, starts a new day, loads and saves the progress and pays the reward. The progress lies in `BountyProgressBook`, whose dictionaries, locks and flags are public, so no class owns the state. The start of a new day is written three times and the list of changed rows three times. Some code can never run: no tier of `BountyTierCatalog` asks for material (`BountyObjectiveKind.DeliverMaterial`), nothing writes `BountySlotState.Claimed`, `RewardPotential` is always 0, and outside the policy `BountyBoardPolicy.MaterialTargets`, `BonusRewardItems` and `BossRewardItemId` have no reader. `SetBountyService` exists for three tests. `server/Carbon.Application/World/WorldBoss/WorldBossService.cs` (995 lines) runs the fight with the world boss. In the same class it searches the map for open ground over many ticks, and it pays the claims of players in every world, with branches for the kind of world.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- One pull request per feature. They share no file but the lists of `WorldComposition`, `WorldFeatures` and `WorldTickOrder`.
- The code that can never run goes first, in its own commit: delivering material on the server and in the client, `BountySlotState.Claimed`, `RewardPotential` with the delegate that grants experience, `MaterialTargets`, `BonusRewardItems`, `BossRewardItemId`, `SetBountyService`. The numbers of the enums keep their places, and the number 3 of both enums is not used again. The fields of the packet stay: removing them needs an ADR.
- `BountyDay` in `engine/Carbon.Economy/Bounties` is one day of one hero: contracts, progress, turns. It starts a new day, counts a kill, accepts, gives up and claims, and lists the changed rows. It has no lock, no clock and no store. `BountyContractTemplate` moves with it. `Carbon.Economy` gets a project reference to `Carbon.Contracts.Items`; core rule 3 allows it, and the pull request says so.
- Start of a new day, as today: the way of a kill does it only when nothing is unsaved; opening the board and entering the world first hand over the changed rows and then start it.
- `BountyProgressBook` (one for the server) takes `IBountyStore` and is the only class that loads and writes progress. Outside it only its methods are visible. It takes `OnPlayerEntered`, `WaitForPendingHydrationsAsync`, `OnPlayerRemovedLocked`, the flush methods, `WriteBatchAsync` and `EnsureHydratedAsync`. `BountyService` loses its store and keeps the roll and the policy in `Carbon.Application/Bounties`.
- `BountyBoardService` (one per world) shows the board, runs the commands of prompt 191 and pays through `RewardDelivery` of the prompt bag-told-by-one-class. `WorldBountyCoordinator` goes.
- `WorldBossSpotSearch` finds open ground for the boss over several ticks. It takes every method and number of the search (`SearchWorldBossSpotLocked`, `NextWorldBossTryLocked`, `PrepareSites`, `TryDrawWorldBossTileLocked`, `IsOpenGroundLocked`, `IsFreeOfPropsLocked`, `IsBuiltAroundLocked`, `IsInClearance`). The same seed gives the same tiles for ten turns.
- `WorldBossClaimService` (one per world) pays claims: `PayWorldBossClaimsLocked`, `PayWorldBossShareLocked`, `GiveWorldBossItemLocked`. `WorldBossService` keeps the fight and exists only in the Overworld, so the branches for the kind of world go.
- In the Overworld once a second: the boss, the claims, the status, in this order. Both services are steps in `WorldTickOrder`. A claim is paid after the lock of the claim board is released.
- The rules of prompt 191 stay: a wallet at its cap, giving a bounty up, the notice. Nothing is allocated for a kill.

## Tasks

1. Write first on the old code: a table of the three starts of a new day with and without unsaved rows; ten turns of the search for open ground from fixed seeds; the order of boss, claims and status in one second.
2. Bounty: delete the dead code, then `BountyDay` with its tests in the engine.
3. Bounty: `BountyProgressBook` as the owner, then `BountyBoardService`; delete `WorldBountyCoordinator`.
4. Boss: `WorldBossSpotSearch`, then `WorldBossClaimService`; delete the branches for the kind of world.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `BountyAndWaystoneTests`, `BountyJourneyTests`, `BountyPayoutTests`, `StoreRoundTripTests`, `AchievementWorldTests`, `WorldDirectoryEntryFaultTests`, `KillRewardAllocationTests`, `IncomeSourceTests`, `WorldBossWorldTests`, `WorldDirectoryLeftoverTests` (BossClaim), and in the engine `WorldBossTests` and `WorldBossRulesTests`. Written first: the three records of task 1.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Sizes of rewards, daily limits and caps, packets, stores, the art and the texts of the board.
- Beside this prompt may run: actions-in-parts, storage-in-parts (pull requests 3 and 4), arenas-in-parts, and every prompt of this list outside `server/Carbon.Application/World`.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
