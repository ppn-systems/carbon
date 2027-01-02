# ADR-195: Bounty Ticket Stage Gate for the Lucky Wheel

- **Date:** 2026-12-27
- **Status:** Accepted
- **Amended by:** [ADR-224](ADR-224-a-bounty-worth-its-rank.md) (2027-01-02: D1 to D3; the stage gate of the ticket goes).
- **Scope:** `engine/Carbon.Economy`, `server/Carbon.Application`, `resources/config`, `tools/balance-sim`, `tests/`
- **Amends:**
  - [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md) (daily bounty ticket payouts)
  - [ADR-082](ADR-082-lucky-wheel-fortune-teller-and-multi-tier-prize-pool.md) (lucky wheel ticket source and stake)

## Context

The 16-wedge lucky wheel ([ADR-082](ADR-082-lucky-wheel-fortune-teller-and-multi-tier-prize-pool.md)) has a fixed, non-scaling expected value (`236` gold), tuned below stage `35`'s bounty-gold stake (`240` gold). However, `economy.json:bounty.goldPerStage` (`10`) caps early-stage daily bounty gold at `25`, `79`, and `156` gold per ticket across bands `1–7`, `8–19`, and `20–34`, causing `docs/balance/violations.csv` to report three `wheel-stake` warnings. Lowering wheel prizes to `<= 25` gold would destroy mid- and late-game wheel rewards.

## Decision

- **D1 — Configurable Stage Threshold (`economy.json:bounty.minTicketStage`)**:
  - Add `MinTicketStage` (`minTicketStage` in JSON, default and shipped value `35`, validated `>= 1`) to `BountyConfig` (`engine/Carbon.Economy/Config/BountyConfig.cs`).
- **D2 — Claim-Time Gold Conversion Without Wire or Schema Changes**:
  - `BountyService.FillCharacterContracts` deterministically computes `TicketFallbackGold` in `[spec.MinGold, spec.MaxGold]` for every ticket-rolled `BountyContractTemplate` using `_rollKey.Hash` without altering the slot RNG stream, `BountyBoardState`, or `WireProtocol.Version`.
  - At claim time in `BountyPayment.PayLocked`, if `tables.Bounty` is configured and `StagePower.GetEquivalentStage(state.Power) < BountyConfig.MinTicketStage`, a ticket-rolled contract is converted to gold (`TicketFallbackGold` capped by `BountyConfig.GetGoldCap(stage)`), grants zero `lucky_spin_ticket` items, and passes the converted contract to `BountyClaimAftermath.RecordLocked` so chat announces `"gold"` with the paid amount instead of `"ticket"`.
  - Characters at or above `MinTicketStage` receive the rolled `lucky_spin_ticket` stack and a `"ticket"` notice as before. Subterranean Boss Crypts keep their rare `lucky_spin_ticket` drops.
- **D3 — Balance Simulation Alignment**:
  - `BountyRewardModel.Measure` values the `TicketChancePercent` slice as capped gold for stages below `MinTicketStage`.
  - `LuckyWheelRewardModel.Measure` omits bands where daily bounties never issue tickets (`MaxLevel < MinTicketStage`), while bands reaching `MinTicketStage` continue to report positive ascending `Stake` and fail `Critical` if `ExpectedValue > Stake`.

## Alternatives considered

- **Lowering lucky wheel prizes to `<= 25` gold**: Rejected because it would gut mid- and late-game wheel rewards.
- **Removing `TicketChancePercent` from `Wood`/`Bronze`/`Iron` tiers**: Rejected because `LuckyWheelRewardModel` measures stake across all eight `BountyTierCatalog` slots, so `Silver..Mythic` would still trigger `wheel-stake` warnings at stages `1–34`.
- **Emitting `Stake = 0` for early bands**: Rejected because `IncomeSourceTests` requires `w.Stake > 0d` and `236 > 0` would produce false `wheel-stake` warnings.

## Consequences

- Early-stage characters (`stage < 35`) earn capped gold instead of `lucky_spin_ticket` from daily bounties, eliminating all `wheel-stake` warnings in `docs/balance/violations.csv`.
- Zero wire protocol, database schema, or UI changes are required because open bounty offers already hide mystery rewards until claim.
