# ADR-229: Charges are set down, not thrown

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-228](ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md) (D5 in how a charge leaves the hand, D10 in what the event tells)
- **Scope**: `contracts/`, `engine/`, `server/`, `app/`, `resources/`

## Context

ADR-228 D5 throws a charge up to five tiles far. A throw lands between tiles, so it is hard to put a charge right beside a rock, and its circle is seen only when it burns already. A charge is made to open rock, where seeing the circle first saves a wasted one. The owner decided that charges are set down on a tile like a crop, and never thrown.

## Decision

- **D1 — A tile within reach.** A charge is set down on the centre of the tile aimed at, at most two tiles from the hero. Further away nothing is set down; the point is not moved to a nearer one.
- **D2 — Where it can lie.** On ground a hero can stand on, with nothing solid on the tile and no wall between. Monsters, players, pets and things on the ground do not block a tile. One rule in `engine/` decides, for the server and for what the client shows.
- **D3 — Seen first.** With a charge in hand the client shows the charge faintly on the tile aimed at, with the circle it will blast, and shows when the tile does not take one.
- **D4 — No throw is left.** The flight, its reach in the item's data and the point it came from in the event all go. The event tells the tile, how far the charge reaches and when it goes off.

The rest of ADR-228 stays: what a charge breaks and hurts, its numbers, where it is refused, how long it burns and that one burns for a player at a time.

## Alternatives considered

- **Throwing and setting down.** Rejected by the owner.
- **Setting down at the nearest tile when one aims too far.** Rejected: the charge would lie where nobody pointed.

## Consequences

- Nobody strikes monsters from afar with a charge; the hero has to walk out of the circle.
- A rock is opened from the tile beside it, which the reach of the smallest charge, 1.5 tiles, covers.
