# ADR-206: Asleep in the bed

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 379)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amends**: [ADR-018](ADR-018-rest-need-sleep-and-sit.md) (what a bed is, who holds it and who learns of a rest)

## Context

A sleeper keeps the place where T was pressed, so it lies on the floor beside the bed. Nothing at a bed says that a
key does something. Only the resting player learns of the rest, so others see a sleeper or a sitter standing.

## Decision

- **D1 One rule of reach.** `BedSearch` in `engine/` finds the bed a player would lie in: a bed is its whole piece, known
  by its anchor and rotation, and it is in reach when the centre of either of its tiles is within
  `needs.json:bedReachTiles`. The server asks it on the tick, the client for the key hint.
  Who may rest is one rule beside it, `RestRule`: nobody in the tower or a rift, swimming, sailing, riding or flying.
- **D2 The body does not move.** The server keeps the position. The client draws a sleeper in the bed, head on the
  pillow, under the blanket, and clicks find them there. The movement into the bed and out of it is eased; with reduced
  motion it is instant.
- **D3 One bed, one sleeper.** A taken bed is passed over for a free one in reach. With none free, resting sits. The
  server decides on the tick, so two presses at once give the bed to one.
- **D4 Others see it.** `RestChangedEvent` (`EntityOpCode.RestChangedEvent`) carries the network id, the `RestMode` and,
  for a sleeper, the anchor of the bed. It is sent when either changes, to the player and everyone who knows them, and to
  an observer whose view the resting player enters, right after the spawn. It is not a column of the delta batch: it
  changes seldom. A bed broken during the tick wakes its sleeper before the night is counted. One tick step, run after everything that may end a rest, compares each player with what was last told,
  so no way of waking can forget to say it. A player who leaves is despawned, which drops the rest with them.
- **D5 The bed art has a cover.** `coverShapes` of a structure's art are drawn over a figure that lies in the piece.
- **D6** No version number is raised and nothing old is supported (the owner's word).

## Alternatives considered

- **Move the body onto the bed:** a new collision rule, a position to save and to restore, and a sleeper who is hit would
  stand inside the furniture.
- **A column of the delta batch:** bytes on every row for a value that changes a few times a day.
- **Fields on `EntityEnteredViewEvent`:** two ways to say the same thing, and a spawn told again would need the player
  state in the entity picture.

## Consequences

- Client and server are updated together.
- A new way to end a rest needs no code of its own to be seen.
