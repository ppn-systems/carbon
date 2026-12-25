# ADR-142: An item may wear and not be repaired

- **Date**: 2026-12-25
- **Status**: Accepted on the owner's delegation
- **Amends**: [ADR-028](ADR-028-material-repair-per-item.md) D1. Its other decisions stand.
- **Scope**: `engine/Carbon.Items`, `resources/config/repair.json`

## Context

ADR-028 D1 puts every item with durability into one material family, so every worn item can be repaired. The durability of a watering can is its water ([ADR-103](ADR-103-farming.md)). Repairing it sold water for wood or gold, far from any water.

## Decision

- **D1 — `repair.json` has `notRepairable`**, a list of item codes that wear but cannot be repaired. Every item with durability is in exactly one place: one family, or this list. The loader refuses a file that leaves one out, lists one twice, or lists an item without durability, and names the item. The watering can is the first.
- **D2 — Such an item has no quote.** `RepairTable.TryQuote` answers `NotRepairable`, so the server refuses it and the repair window does not list it.
- **D3 — It is not warned about.** The "about to break, repair it" warning of [ADR-035](ADR-035-items-break-at-zero-durability.md) is sent for repairable items only. The notice that an item broke is sent for every item.

## Alternatives considered

- **Keep the can in the wood family and price it high.** Water would still be for sale away from water.
- **Give the can no durability and count its water elsewhere.** That changes the saved item for a rule the config can state.

## Consequences

- A repair config without a place for every wearing item does not load, as before.
- No wire or save format change.
