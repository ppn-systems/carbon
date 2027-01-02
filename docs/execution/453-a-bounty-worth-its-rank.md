# 453 — A bounty worth its rank

> **Type:** feat
> **Scope:** `server/Carbon.Application/World/Bounties`
> **Depends on:** ADR-224 accepted. 446 touches `server/Carbon.Application/World/**` and the quest views; whoever merges second merges `master`.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Adventures/Bounties/**`
> - `engine/Carbon.Economy/Bounties/**`, `engine/Carbon.Economy/Config/**`
> - `server/Carbon.Abstractions/World/**`
> - `server/Carbon.Application/Bounties/**`, `server/Carbon.Application/World/Bounties/**`
> - `server/Carbon.Application/World/Hosting/Composition/**`
> - `app/Carbon.App.Abstractions/World/Activities/Runs/**`
> - `app/Carbon.App.Networking/Activities/**`, and the file that words `SystemNoticeKind.BountyClaimed`
> - `app/Carbon.App.Hud/Activities/Bounties/**`
> - `resources/config/economy.json`, `resources/localization/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/gameplay/economy.md`, `docs/gameplay/progression.md`, `docs/balance/**`
> - `docs/adr/ADR-195-bounty-ticket-stage-gate.md` (one pointer line), `docs/screenshots/453-a-bounty-worth-its-rank/**`

## Context

The owner asked why the bounty board pays so little gold, and wants contracts that can pay gold, Diamonds and tickets together and sometimes shorten a skill training. [ADR-224](../adr/ADR-224-a-bounty-worth-its-rank.md) decides how.

## Findings

- Verified: `BountyConfig.GetGoldCap` knows only the stage, so at stage 6 every rank is cut to 60 gold, in `BountyPayment.PayLocked` and in `BountyDay.Offers`.
- Verified: `BountyService.FillCharacterContracts` makes one roll of 100 that gives a ticket, Diamonds or gold, never two. The result is not stored; it is rolled again from the board's day, turn and stamp.
- Verified: `BountyPayment` can already pay gold, Diamonds and an item in one claim; `BountyClaimAftermath` tells only one of them.
- Verified: `SkillTrainingService.TryShortenSkillTraining` shortens a running training and ends it when nothing is left; `KillTrainingTrim` uses it in singleplayer.
- Verified: a Mythic contract takes about a quarter of an hour by `BountyRewardModel`, a Wood one under ten minutes.

## Tasks

1. The gold cap by rank (D1), the same number on the board and in the payment.
2. Gold in every contract, Diamonds and tickets each by a roll of their own, at every stage (D2, D3). Remove `minTicketStage`, `TicketFallbackGold` and what only they need.
3. The shortened training (D4). Chance and minutes of each rank stand beside the other numbers in `BountyTierCatalog`:

   | Rank | Chance | Minutes |
   | :--- | :--- | :--- |
   | Wood | 20 % | 5–10 |
   | Bronze | 25 % | 10–15 |
   | Iron | 30 % | 15–30 |
   | Silver | 35 % | 20–40 |
   | Gold | 40 % | 30–60 |
   | Platinum | 45 % | 45–90 |
   | Mythril | 50 % | 60–120 |
   | Mythic | 60 % | 120–240 |

   A training that ends by it ends as any other does.
4. The claim's line names everything that was paid, in one sentence, and how long the training became shorter or that it is done. It is a joy to read when all three came.
5. The board: `Một trong ba` and the `hoặc` go. The page shows the sure gold first, and under `Có thể thêm` / `May also bring` the Diamonds, the tickets and the time of training, with words or a tip that say it needs a skill in training. The cards keep their three lines. The small window shows nothing cut.
6. `Carbon.BalanceSim`: `BountyRewardModel` counts the gold in full and the ticket's value on top; `wheel-stake` goes. Where a rank passes `IncomeSourceRow.Limit`, lower its factor in steps of 0.1, keep the factors rising, and write the final ones in the PR. Renew `docs/balance/`.
7. Tests: the cap of each rank on the board and in the wallet; a contract that pays all three in one claim; the rolls are independent and the same after a restart; a ticket at stage 1; the training is shortened, ended, and untouched without one; a full wallet refuses the whole claim and nothing is shortened.

## Constraints

- The offer does not tell the roll before the claim.
- Rolls come from the bounty key (ADR-026); the client never rolls.
- No change to turns, to one contract at a time, to kill counts or to the chances of Diamonds and tickets.
- No version is raised and no old save is looked after.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep -n "minTicketStage\|MinTicketStage\|TicketFallbackGold" -- engine server tools resources contracts` finds nothing.
- [ ] The tests of task 7 pass, and fail when the change is reverted.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have, and the PR gives the bounty income of each stage band before and after.
- [ ] Screenshots of the board and of the claim's line, in both languages, at the smallest and a wide window; you have looked at them.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The prizes of the lucky wheel.
- The singleplayer shortening by kills.
- Quests.
