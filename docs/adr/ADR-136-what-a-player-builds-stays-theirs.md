# ADR-136: What a player builds stays theirs

- **Date**: 2026-12-25
- **Status**: Accepted (on the owner's delegation)
- **Scope**: `engine`, `server`, `desktop`
- **Amends**: [ADR-046](ADR-046-construction-upgrades.md) (who may modify a structure)
- **Amended by**: [ADR-192](ADR-192-a-floor-under-what-stands.md) (who may lay a floor under a piece)

## Context

A swing damaged any structure without asking who swung and without a line of sight, so a stranger emptied a locked house through its wall and anybody could remove the balloon that leads to town for ever. The right to change a piece was written out in several places, a floor forgot its owner as soon as something stood on it, an upgrade by a guest took the piece from the host, and most generated pieces of Skyhaven had no owner.

## Decision

- **D1: one rule, in one class** (`BuildAuthority`). It answers for a blow, taking down, repair, packing up, replacing, cancelling a site and the no-roof mark, in this order: a faction's piece is that faction's alone; a piece nobody owns is everybody's; otherwise its owner and those they trust, the owner of the floor it stands on (not that owner's guests), and an operator in creative mode.
- **D2: a blow is a change.** A swing at a structure needs the line of sight of every other order (`TileReach.IsInSight`) and the right of D1. A refused blow changes nothing; the striker alone is told the piece's unchanged state, and the client says "Not your building" at most once in 3 seconds. Monsters, traps and base defence are unchanged.
- **D3: nobody is a prisoner.** A walled-in player may break the piece that holds them: a solid piece in sight and reach that stores nothing (not a chest, not a furnace). Walled in means that the tiles they can walk or swim to from their own, with every door counted as open, are a closed area of at most `RoomDetector.DefaultMaxRoomTiles` (300) with no ladder, cave mouth or balloon in it. Rock, cliffs of more than one level and what others built close the area. Water, which every hero swims, trees and boulders do not; a cliff is crossed only on an unbroken wooden bridge, as movement does. Whoever walls themselves in is no prisoner: a piece the player may change (their own, a trusted player's, nobody's) counts as open. It is asked only after a stranger's piece was struck.
- **D4: the floor keeps its owner.** On another owner's floor only who D1 allows may build. `StructureRecord.FloorOwnerId` (0 without a floor) remembers the owner of the floor beneath and gives the floor back to them; a base defence ruin remembers it too. The chunk format and the schema version rise by one, and older worlds are refused (ADR-119). The value is not sent to clients.
- **D5: an upgrade changes the piece, not the owner.** A replacing site belongs to the owner of the piece from the start, to the builder when nobody owned it. The materials come from whoever builds.
- **D6: the world's own pieces have an owner.** Every tile Skyhaven places, the balloon included, is recorded as the village's.
- **D7: a world without building refuses every building order**, placing from the hand included. Opening a door is not building.

## Alternatives considered

- **Anybody may break anything, as before.** Rejected: nothing a player builds or stores is safe while they are away.
- **Land claims.** Rejected: whatever claims the land, for example a ring of torches, would take ground nobody built on. Rights follow pieces and floors.
- **Free a walled-in player by teleporting them.** Rejected: it is a travel shortcut for anyone who walls themselves in on purpose.

## Consequences

- Breaking a stranger's house needs a monster or a base defence battle; players cannot.
- Closing oneself in with one's own blocks against a stranger's house gives no right to break it.
- A generated piece without a record, such as a cavern crypt chest, is still nobody's.

## Note, 2026-12-25 (prompt 227): the no-roof mark reaches everybody near

The mark of D1 was saved and sent with a chunk, but a change to it reached no other client. `MapStructureChanged` now carries `NoRoof`, because the mark is part of the tile's state: the server fills it from the grid for every sender, and the client keeps no value of its own. A wire change, accepted on the owner's delegation; older clients are not supported.

On a tile without a record inside a closed room, the right is asked of the owners of the walls (`RoofMarkRight`).

## Note, 2026-12-25 (prompt 227): frames

A frame, a site not yet built, may be cleared by whoever D1 allows: its builder, the builder's guests, the owner of the floor below and an operator in creative mode. A character has at most 64 open frames without any material, because a free frame blocks its tile for as long as it stands; one more is refused. Frames with material are paid for and have no limit.
