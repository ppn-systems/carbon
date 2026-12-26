# 207 — Rift and tower: the run apart from its rules, its desk and its reward

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 165, 168, 170, 171. The tower and rift pull requests also wait for 191 and bag-told-by-one-class.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Application/World/Rift/**`
> - `server/Carbon.Application/World/Tower/**`
> - `server/Carbon.Application/World/Persistence/**`
> - `server/Carbon.Application/World/WorldComposition.cs`
> - `server/Carbon.Application/World/WorldFeatures.cs`
> - `server/Carbon.Application/World/WorldTickOrder.cs`
> - `server/Carbon.Application/World/SharedWorldState.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Combat.Tests/**`

## Context

Three services in `server/Carbon.Application/World` have several reasons to change. `Rift/RiftService.cs` (1,002 lines): what a drawn rule of a rift does is spread over eight methods (for example `StepRiftLocked`, `SpawnRiftMonsterLocked`, `OnRiftMonsterKilledLocked`, `IsInRiftPool`), so a new rule touches all of them. The same class pays the reward and writes the letter. `Tower/TowerService.cs` (833 lines) holds the run in the tower, the desk of the tower keeper in the town, and the best floor that is not saved yet, with a copy of the save loop of `RiftLedger.SaveAsync`. `War/GuildWarService` (521 and 591 lines in two partial files) holds challenges, offers, sign-up, the match, the results of the day with the renown, the saves and the status messages. `GuildWarMatch` has public setters for `Phase`, `PhaseEndTick`, `Arena`, `Outcome` and `Winner`, so any class can put a match into a phase it must not reach.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Every pull request named below is the work of one session on one branch. The first message of your session names your part; the other parts are out of scope for you, and so are their paths. The coordinator starts the next part when the one before is merged. Without a named part do the first one that is not on master yet.
- Two pull requests: tower, rift. The war is prompt 266, not this one. They share no file but the lists of `WorldComposition`, `WorldFeatures` and `WorldTickOrder`.
- `TowerLedger` (one for the server, in `SharedWorldState` of prompt 165) takes `ITowerStore` and holds best floors that are not saved yet: `SaveTowerBestAsync`, `LoadTowerProgressAsync`, `GetUnsavedTowerBest`. It looks into its own memory before it reads the row of the store, so nobody hands an unsaved floor along any more.
- `TowerKeeperService` (one per world) is the desk: ask, progress, claim, payment (`QueryTowerAsync`, `ClaimTowerRewardAsync`, `DrainTowerPaymentsLocked`, `FailPendingTowerPayments`, `PayTowerRewardLocked`). A claim is marked before the payment and given back when the payment fails. Its step stands directly before the step of the tower. `TowerService` exists only in the tower world; `_isTowerWorld` and `HasStore` go.
- The loop 'copy the changed rows, save each one, forget a row only if it did not change meanwhile' is written once in `World/Persistence` by the tower pull request. A small last commit, after tower and rift have landed, lets `RiftLedger` use it.
- `RiftModifierEffects` holds what each drawn rule does when a monster appears, on a tick, on a hit and on a kill. A new rule then touches the enum, `RiftRules` and this class. The order inside a tick stays: respawn, room check, dead members, withering, blasts, pool, last health. The counts of blasts are cleared after all members. Monsters are healed in the pass that counts them.
- `RiftRewardService` pays the end of a run: shares, items, letters, progress. The ledger is saved before the wallet, the bag and the letters. `_payouts` and `_rewards` move along. `RollRiftModifiers` and `RiftNow` go to `RiftOfferService` of prompt 170. `_isRiftWorld` goes. `DebugRiftClearRooms` stays, because the screenshot tool calls it.
- Fallbacks go: the tick rate of 30 when none is given, and the store that may be null.
- Rewards go through `RewardDelivery` of the prompt bag-told-by-one-class. The rules of prompt 191 stay. Nothing is allocated per tick.

## Tasks

1. Tower, tests first on the old code: payment and end of a run in the same tick; an unsaved floor asked at the desk; a full wallet and a locked bag give the claim back. Then the ledger and the desk.
2. Rift, tests first on the old code: withering, blast and pool on one member in one tick; a letter only after the progress is stored; the same key draws the same two rules. Then the effects and the reward.
4. The last commit that lets `RiftLedger` use the common save loop.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `TowerWorldTests`, `TowerStoreTests`, `RiftWorldTests`, `RiftStoreTests`, `ArenaBossTests`, `FairFightArenaTests`, `GuildWarWorldTests`, `FairFightWarTests`, `FairFightLingerTests`, `GuildWarTests` in the engine, `SaveAtomicityTests`, `ServerTickAllocationTests`, and the text of the scripted run. Written first: the tests named in the three tasks.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Journeys into and out of an arena (prompt 170), stores and tables, sizes of rewards, packets, the numbers of `RiftRules` and `TowerRules`.
- Beside this prompt may run: actions-in-parts, storage-in-parts (pull requests 3 and 4), bounty-and-boss-in-parts, and every prompt of this list outside `server/Carbon.Application/World`.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
