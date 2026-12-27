# 360 — Gate early-stage bounty lucky spin tickets so wheel spins never beat their stake

> **Type:** feat
> **Scope:** engine/economy, server/bounties, resources/config, tools/balance-sim
> **Depends on:** 359 (shared `docs/balance/**` and `tools/balance-sim/**`); active neighbours 346 part 2 (`docs/gameplay/{economy,quests}.md`, `docs/balance/README.md`) and 353 part 2 (`contracts/` packet renames)
> **Declared paths:**
> - `docs/adr/ADR-195-bounty-ticket-stage-gate.md`
> - `docs/adr/ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md`
> - `docs/adr/ADR-082-lucky-wheel-fortune-teller-and-multi-tier-prize-pool.md`
> - `resources/config/economy.json`
> - `resources/config/README.md`
> - `engine/Carbon.Economy/Config/{BountyConfig,EconomyConfig}.cs`
> - `engine/Carbon.Economy/Bounties/**`
> - `server/Carbon.Application/Bounties/**`
> - `server/Carbon.Application/World/Bounties/**`
> - `server/Carbon.Application/World/Hosting/Composition/SettlementParts.cs`
> - `tools/balance-sim/Carbon.BalanceSim/{BountyRewardModel,LuckyWheelRewardModel,BalanceReportWriter}.cs`
> - `tests/engine/{Carbon.Economy.Tests,Carbon.Configuration.Tests}/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/balance/**`
> - `docs/gameplay/{economy,quests}.md`

## Context

`docs/balance/violations.csv` reports 3 `wheel-stake` warnings in bands `1–7`, `8–19` and `20–34` because the 16-wedge lucky wheel (ADR-082) has a fixed non-scaling expected value (`236` gold, tuned below stage `35`'s stake of `240`), while `economy.json:bounty.goldPerStage` caps early bounty gold at `25`, `79` and `156` gold per ticket across all eight `BountyTierCatalog` slots. Lowering wheel prizes to `<= 25` gold would destroy the wheel's mid- and late-game rewards. Instead, reserve **ADR-195** (amending ADR-077 and ADR-082 with one dated pointer line in each): daily bounties claimed by a character below a configurable stage threshold (`economy.json:bounty.minTicketStage`, shipped as `35`) pay capped gold instead of `lucky_spin_ticket`, while subterranean Boss Crypts keep their rare dungeon ticket drops.

## Findings

- Verified: `BountyDay.Offers` (`engine/Carbon.Economy/Bounties/BountyDay.cs`) hides every open contract's mystery reward roll (`RewardItemId: 0, RewardItemCount: 0`) until the claim, so gating tickets at claim time requires zero wire or UI changes.
- Verified: `BountyService.FillCharacterContracts` (`server/Carbon.Application/Bounties/BountyService.cs`) deals the 8 contracts deterministically from `(characterId, dayNumber, turnNumber, stamp)` without knowing the character's Power or stage, and currently rolls `rolledGold` only in the `else` branch when neither tickets nor diamonds hit.
- Verified: `BountyPayment.PayLocked` (`server/Carbon.Application/World/Bounties/BountyPayment.cs`) runs on the world tick at claim time, already computes `goldCap` from `state.Power` via `BountyGoldCap`, and passes `contract` into `BountyClaimAftermath.RecordLocked`, which inspects `contract.RewardItemId != 0 && contract.RewardItemCount > 0` to choose `"ticket"` vs `"gold"` in `SystemNoticeKind.BountyClaimed`.
- Verified: `DocumentDefaultGuardTests` (ADR-170 D4) forbids `init` property initializers on JSON config types; `BountyConfig` uses `{ get; set; } = ...`, and `BountyConfigTests` checks invalid `bounty` values in `EconomyConfig.LoadFromJson`.
- Verified: `IncomeSourceTests.ShippedConfig_MeasuresEverySource_AndTheWheelStaysUnderItsStake` asserts `data.Wheel.Should().NotBeEmpty().And.OnlyContain(w => w.ExpectedValue > 0d && w.Stake > 0d)` and `data.Wheel[0].Stake < data.Wheel[^1].Stake`.
- Suspected: `none`

## Tasks

1. Write `docs/adr/ADR-195-bounty-ticket-stage-gate.md` (`Status: Proposed`, or `Accepted` only if delegated; state Context, Decision `D1..D3`, Alternatives considered, Consequences) and add one dated amendment pointer line to ADR-077 and ADR-082.
2. Add `minTicketStage` (`35` in `resources/config/economy.json` under `bounty`) to `BountyConfig` (`{ get; set; } = 35;`, validated `>= 1` in `EconomyConfig` with a refusal test in `BountyConfigTests`).
3. Ensure every contract rolled by `BountyService` has a deterministic gold payout available when a ticket roll is converted to gold at claim time for a hero whose equivalent stage (`StagePower.GetEquivalentStage(state.Power)`) is below `BountyConfig.MinTicketStage`, without mutating stored `BountyBoardState` or breaking `WireProtocol.Version`. At claim time in `BountyPayment.PayLocked`, a hero below `MinTicketStage` claiming a ticket-rolled contract receives gold (capped by `BountyConfig.GetGoldCap(stage)`) and zero tickets, and `BountyClaimAftermath.RecordLocked` reports `"gold"` with the paid gold amount rather than `"ticket"`; a hero at or above `MinTicketStage` receives the rolled `lucky_spin_ticket` stack as before.
4. Update `BountyRewardModel.Measure` so stages below `MinTicketStage` count the `TicketChancePercent` slice as capped gold rather than `ticketValue`, and update `LuckyWheelRewardModel.Measure` so bands where daily bounties never issue tickets (`MaxLevel < MinTicketStage`) are not reported as bounty-staked wheel bands (while bands reaching `MinTicketStage` continue to report positive ascending `Stake` and fail `Critical` if `ExpectedValue > Stake`). Update `BalanceReportWriter` and living docs (`docs/gameplay/{economy,quests}.md`, `resources/config/README.md` if applicable, obeying `LivingDocumentTests`) and regenerate `docs/balance/**`.
5. Add engine, host and balance-sim tests covering: `BountyConfig` validation; below-threshold claim paying capped gold + `"gold"` notice and zero tickets; at-or-above-threshold claim paying tickets + `"ticket"` notice; and `LuckyWheelRewardModel` / `BountyRewardModel` / `IncomeSourceTests` agreement with `0` `wheel-stake` warnings on shipped config.

## Constraints

- No wire packet, opcode or database schema changes (ADR-073, ADR-119).
- Obey `DocumentDefaultGuardTests` (ADR-170 D4) on `BountyConfig`.
- Plausible wrong result 1: Passing the original `BountyContractTemplate` (still holding `RewardItemId == 369`) to `BountyClaimAftermath.RecordLocked` when converting a low-stage claim to gold — the player receives gold in their wallet, but chat announces `SystemNoticeKind.BountyClaimed` with `"ticket"`.
- Plausible wrong result 2: Simply setting `TicketChancePercent = 0` on `Wood`/`Bronze`/`Iron` in `BountyTierCatalog` — `LuckyWheelRewardModel.Stake` sums over all 8 slots under `GetGoldCap(stage)`, so `Silver..Mythic` would still produce a capped stake of `25–156` gold at stages `1–34` and leave all 3 `wheel-stake` warnings intact.
- Plausible wrong result 3: Emitting `Stake = 0` rows in `LuckyWheelRewardModel.Measure` for bands `1–34`, which breaks `IncomeSourceTests` (`w.Stake > 0d`) and fires false `wheel-stake` warnings (`236 > 0`).
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `ADR-195` exists and ADR-077 / ADR-082 link to it.
- [ ] A character below equivalent stage `35` claiming a ticket-rolled bounty receives capped gold, zero `lucky_spin_ticket` items, and a `"gold"` `SystemNoticeKind.BountyClaimed` notice; a character at equivalent stage `>= 35` receives the rolled `lucky_spin_ticket` stack and a `"ticket"` notice.
- [ ] `dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release` produces `0` critical violations and `0` `wheel-stake` warnings in `docs/balance/violations.csv`.
- [ ] New tests in `BountyConfigTests`, `Carbon.Host.Tests` and `Carbon.BalanceSim.Tests` pass, and fail when the change is reverted.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Changing `lucky_wheel.json` or `lucky_wheel_odds.json` prize tables, removing `lucky_spin_ticket` from Boss Crypt loot, scaling wheel prizes by stage, or addressing `dead-material` (362) and fishing (361).
