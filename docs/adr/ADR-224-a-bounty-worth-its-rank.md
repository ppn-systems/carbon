# ADR-224: A bounty worth its rank

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md) (what a contract pays), [ADR-195](ADR-195-bounty-ticket-stage-gate.md) (D1 to D3: the stage gate of the ticket goes)
- **Scope**: `contracts/`, `engine/Carbon.Economy`, `server/`, `app/`, `resources/config/economy.json`

## Context

A claim pays at most `bounty.goldPerStage` × the claimer's stage in gold, whatever the rank. At stage 6 every rank above Bronze therefore pays the same 60 gold, and the easiest rank pays best for its time. A contract pays gold, Diamonds or lucky tickets, never two of them, and below stage 35 never a ticket. The owner asked for more gold at the higher ranks, for contracts that can pay all three at once, and for a chance that a contract shortens a skill training.

## Decision

- **D1 — The cap grows with the rank.** The most gold a claim pays is `goldPerStage` × stage × the factor of the rank. `economy.json:bounty.goldRankFactors` holds the eight factors, rising from 1: 1, 1.2, 1.5, 1.8, 2.2, 2.6, 4, 6. They are lowered where the balance simulation finds a rank above `IncomeSourceRow.Limit` times hunting; the order never turns.
- **D2 — Gold always, the rest by luck.** Every contract pays its gold. Diamonds and tickets are each rolled for themselves with the chance the rank has today and come on top, so one contract can pay all three.
- **D3 — Tickets at every stage.** `bounty.minTicketStage` and the gold paid in a ticket's place go. ADR-195 guarded against a ticket worth more than the gold given up for it; now none is given up. What a ticket is worth counts as income of the contract instead, and the rule `wheel-stake` goes.
- **D4 — A lesson from the hunt.** While a skill is in training, a contract can also shorten it: chance and range by rank, from 20 % for 5 to 10 minutes at Wood to 60 % for 2 to 4 hours at Mythic. It works in every mode, beside the shortening by kills in singleplayer. Without a skill in training nothing is rolled and nothing is kept.
- **D5 — One roll, before the hunt.** The whole reward is fixed by the contract's own roll, as today, so giving the claim up or starting the server again does not change it. An offer shows what is sure and what may come; the result is told at the claim.

## Alternatives considered

- **A higher `goldPerStage` for all ranks.** Rejected: Wood would stay the best rank.
- **No cap.** Rejected: a stage 10 hero would earn a day's hunting with one Mythic contract that a stronger friend fights.
- **More turns a day, or several contracts at once.** Dropped by the owner.

## Consequences

- Contracts accepted before the update may pay something else than they would have.
- Diamonds from bounties stay as frequent as before.
