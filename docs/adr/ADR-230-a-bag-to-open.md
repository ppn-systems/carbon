# ADR-230: A bag to open

- **Date**: 2027-01-02
- **Status**: Proposed
- **Amends**: [ADR-225](ADR-225-a-tower-without-a-top.md) (D4, D5, D9)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `app/`, `resources/config/`

## Context

After ADR-225 a fifth floor of the tower pays several things drawn at once. The Tower Keeper's window therefore lists everything a chest of each height can hold, the server sends those lists, and a banner shows what was drawn. The owner asked why it is not simply one thing in the bag that the player opens.

## Decision

- **D1 — An item that is opened.** An item can be a bag. Used from the hand like any other consumable, it leaves the bag and what is drawn for it takes its place. No new packet.
- **D2 — What is inside.** `resources/config/item_bags.json` says for each bag how many things are drawn and from what, with their weights. Only the server reads it. The client knows the bag's name and picture.
- **D3 — When it is drawn.** At the moment of opening, from the server's secret gameplay randomness. The bag and its contents change hands in one step, so a bag gives once. Without room for all that can be drawn it stays closed, and the client says why.
- **D4 — The tower pays bags.** A fifth floor passed for the first time pays its gold and one bag of that height. A tenth floor pays a gem bag besides, which holds one gem of a certain level for sure. Heights, weights and gold stay as ADR-225 set them.
- **D5 — The window shows the bag.** For a chosen floor it shows the gold and the bag, not a list of what may be in it. The lists leave the wire. What the hero's own bag has no room for still waits at the Tower Keeper.

## Alternatives considered

- **Draw when the floor is passed and hide the result in the bag.** Rejected: every bag would need a memory of its own and could not be stacked.
- **Open it with a window of its own.** Rejected: the use of an item in the hand exists and is known to the player.
- **Keep the lists in the window beside the bag.** Rejected: that is the clutter the owner objects to.

## Consequences

- Any feature can pay a bag later by adding an entry to one file.
- A player does not know what a bag can hold until they open some.
- Bags can be kept, traded and sold like other items.
