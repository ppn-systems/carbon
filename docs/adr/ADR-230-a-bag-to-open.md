# ADR-230: A bag to open

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-225](ADR-225-a-tower-without-a-top.md) (D4, D5, D9)
- **Scope**: `contracts/`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `app/`, `resources/config/`

## Context

After ADR-225 a fifth floor of the tower pays several things drawn at once. The Tower Keeper's window therefore lists everything a chest of each height can hold, the server sends those lists, and a banner shows what was drawn. The owner asked why it is not simply one thing in the bag that the player opens.

## Decision

- **D1 — An item that is opened.** An item can be a bag. Used from the hand like any other consumable, it leaves the bag and what is drawn for it takes its place.
- **D2 — What is inside.** `resources/config/item_bags.json` says for each bag how many things are drawn and from what, with their weights. Only the server reads it. The client knows the bag's name and picture.
- **D3 — When it is drawn.** At the moment of opening, from the server's secret gameplay randomness. The bag and its contents change hands in one step, so a bag gives once. Without room for all that can be drawn it stays closed, and the client says why.
- **D4 — The tower pays bags.** A fifth floor passed for the first time pays its gold and one bag of that height. A tenth floor pays a gem bag besides, which holds one gem of a certain level for sure. Heights stay as ADR-225 set them. So that a reward stays within twice the worth of hunting, `chestGold` is 36 at the heights from floors 31, 71, 131 and 211 (it was 44, 50, 50 and 50), and the weight of the greater enchant scroll is 14 in `tower_bag_3` (it was 9) and 24 in `tower_bag_4` (it was 14). The owner accepted these numbers on 2027-01-02.
- **D5 — The window shows the bag.** For a chosen floor it shows the gold and the bag, not a list of what may be in it. The lists leave the wire. What the hero's own bag has no room for still waits at the Tower Keeper.

- **D6 — A screen that shows the draw.** Opening a bag brings up one reveal in the middle of the screen: the bag shakes and bursts, each thing drawn rolls past other pictures and comes to rest, the best one last and with the most light. It is a picture of what has already happened: the contents are in the hero's bag before it starts, a press ends it at once, and closing it, dying or losing the connection changes nothing. It never stops the world or takes the keys to move.
- **D7 — One reveal for everything that is drawn.** The reveal knows nothing of bags: it is handed a source picture, the things won, and the pictures to roll past. Any later feature hands it the same. For a bag the server tells these with `ItemBagOpenedEvent` (`0x5940`): the bag, what came out of it, and up to eight other things of the same table as pictures, never a chance.

## Alternatives considered

- **Draw when the floor is passed and hide the result in the bag.** Rejected: every bag would need a memory of its own and could not be stacked.
- **Roll on the client and then ask the server.** Rejected: the server decides, and the picture follows.
- **Give the contents when the reveal ends.** Rejected: a lost connection would lose them.
- **Keep the lists in the window beside the bag.** Rejected: that is the clutter the owner objects to.

## Consequences

- Any feature can pay a bag later by adding an entry to one file.
- A player learns what a bag can hold by opening some and by what rolls past.
- Bags can be kept, traded and sold like other items.
