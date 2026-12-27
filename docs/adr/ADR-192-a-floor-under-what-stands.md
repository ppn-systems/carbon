# ADR-192: A floor under what stands

- **Date**: 2026-12-27
- **Status**: Accepted (on the owner's delegation of prompt 357)
- **Scope**: `engine`, `server`, `desktop`
- **Amends**: [ADR-046](ADR-046-construction-upgrades.md) (where a floor may be ordered, what the ground is asked for), [ADR-136](ADR-136-what-a-player-builds-stays-theirs.md) (who may lay a floor under a piece)

## Context

A piece could stand on a finished floor, but a floor could not be ordered where a piece stood, so a room had to be planned floor first. The ground was asked for what it carries even under a floor, so a roof pillar on a floor laid on sand was refused as "ground too soft".

## Decision

- **D1: a floor carries.** On a finished floor that is not a bridge a piece of any affordance may stand, whatever the ground below. The ground still decides for the floor itself and for whatever stands on bare ground. A bridge carries what it carried.
- **D2: a floor may be laid under what stands.** A floor may be ordered where a station, a piece of furniture, a pillar or a door stands. It is built like any other; when finished it lies beneath the piece, which keeps its hit points, rotation, contents, fire, door state and owner. A different floor that lies there is replaced and gives back the share an upgrade gives. The same floor again is refused. Walls take none.
- **D3: what takes none.** Farm plots and sprinklers, bridges and what stands on them, pieces of a faction, and pieces the world made for itself (`buildable: false`, or no ownership record).
- **D4: whose it is.** Laying or changing a floor under a piece needs the right of `BuildAuthority` to change the piece and, where a floor lies, that floor. It is asked at the order and at every stroke of work. A floor laid where a piece stands belongs, frame and floor, to the owner of the piece, so laying it gives no right over the piece and that owner can always cancel the frame; where a floor lies already it stays its owner's; under a piece of nobody it is whoever lays it.
- **D5: many tiles.** A piece of several tiles may have a floor under some of them. The frame of a floor under a piece blocks nothing. Taking the piece away while the frame is open leaves an ordinary frame.

No new wire or save field: the floor beneath is in `StructureRecord` already, and the client asks its chunk again when the site of such a floor ends.

## Alternatives considered

- **Floors as a layer of their own in the grid:** a new save and wire form for what the record already says.
- **Let the floor order change the record at once:** a floor would cost no work, and cancelling would have to put the old floor back.

## Consequences

The preview, the frame and the finished floor are drawn beneath the piece. A floor frame under a piece keeps another site off that tile until it is finished or cancelled.
