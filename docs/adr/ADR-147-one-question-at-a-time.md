# ADR-147: One question at a time between trade and duel

- **Date**: 2026-12-26
- **Status**: Accepted on the owner's delegation
- **Amends**: [ADR-059](ADR-059-p2p-trade.md) D5 (what makes a player busy). Its other decisions stand.
- **Scope**: `server/Carbon.Application/World/PlayerTrade/`

## Context

While a trade request waits, no duel can be offered to either player (ADR-084). The other way round nothing was asked: a
trade request went through while a duel invitation waited, and accepting the duel then ended it as `Busy`. Anyone standing
near two players could do that to their invitation.

## Decision

- **D1.** A trade request to or from a player for whom a duel invitation waits is refused as `Busy`, on either side of the
  invitation. It is asked where a waiting trade is asked, so the order of the other refusals stays.

## Alternatives considered

- **End the duel invitation when a trade is asked for.** A third player could then take the invitation away.
- **Let both wait.** One of the two answers would still be refused after the player gave it.

## Consequences

- A player with a duel invitation out or waiting cannot be asked to trade until it is answered or runs out.
