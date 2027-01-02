# ADR-228: Rocks that keep a secret, and charges that open them

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-194](ADR-194-mines-worth-the-way-down.md) (what stands in a mine)
- **Amended by**: [ADR-229](ADR-229-charges-are-set-down.md) (a charge is set down, not thrown)
- **Scope**: `contracts/`, `engine/`, `server/`, `app/`, `resources/`, `tools/`

## Context

Every vein shows what it is, so mining holds no surprise, and there is one way to mine: the pick. The owner wants large rocks whose content nobody knows before they break, and explosives. Both belong to the mines and to the underworld of ADR-227.

Three things bound the design. The client builds the same ground as the server from a public seed, so whatever the generator knows, a changed client knows too. The ground itself is never changed or saved (ADR-133). Players do not harm each other outside a duel or a guild war (ADR-084).

## Decision

### Great rocks

- **D1 — One look.** The generator puts great rocks among the ore of a mine and of the underworld, by seed as it puts veins. All great rocks of a place look alike. Kind, colour, size, hardness and remnant say nothing of what is inside. They take the place of some plain boulders; the shares of the ores stay.
- **D2 — Decided when it breaks.** What is inside is drawn on the server at the moment the rock breaks, with a key of gameplay entropy (ADR-026). Before that it exists nowhere: not in the world, not on the wire, not in a saved file. The chances stand in `treasure.json`, which no client has.
- **D3 — What it may hold.** Always some stone, and one thing more by the strength of the place: nothing else, coal, an ore, mana crystal, a rough gem, or a monster that comes out. Never starfall ore. What falls out lies there for anyone, as with a vein. If no monster can come, the rock gives its most common ore.
- **D4 — Hardness** follows the strength of the place, as with the motherlode, and a pick of a fitting tier opens every rock. Nobody needs a charge. Like all stone it does not grow back.

### Charges

- **D5 — Three charges**, small, iron and ember: things one makes at the alchemy table from what there is, used from the hand. A click throws the charge to the point aimed at, at most five tiles away; at one's own feet it is laid down. It burns for three to four seconds and goes off. A warned circle shows everyone how far it reaches.
- **D6 — What it breaks.** Rock, ore, great rocks and stalagmites in reach whose harvest tier it has, each once, at most twelve to a charge. They give their plain yield, by the same step as with a pick. It breaks no starfall vein, takes at most half a stage from a motherlode, and does nothing to trees, crops, chests or anything built, whoever owns it. Ground and bedrock stay as they are.
- **D7 — Whom it hurts.** Monsters, as a blow of the one who threw it, with all that follows for credit and loot; and the thrower, by a share of full health that can kill. No other player, villager or pet is hurt: with harm to others one could kill by it where ADR-084 forbids it.
- **D8 — Where not.** Not in a town, a duel, a guild war, the tower or a rift, and not from a saddle or a boat.
- **D9 — Short-lived.** A lit charge is not saved. If the thrower is gone when it goes off, rocks break and nobody is hurt or credited. One charge burns for a player at a time. A charge does not light another.
- **D10 — On the wire.** One new event tells of a lit charge: from where, to where, how far it reaches, when it goes off. Throwing uses the request there is for using what is in the hand. Broken rock and hits arrive as they do today.

### Walls that give way

- **D11 — Cracked walls.** In some mines, and in the underworld, the generator closes the narrow mouth of a side chamber with a cracked wall. It is a prop, looks different from rock, and only an iron or an ember charge opens it. The chamber holds more than the ground outside. No way to a ladder, shaft, chest, cache, warden or ascent ever leads through one, and no other wall can be opened.

## Alternatives considered

- **Draw the content in the generator.** Rejected: a changed client would mark the gems on its map.
- **Dig any wall.** Rejected for now: ground would have to be saved, sent, walked and lit anew, and a raised format is not wanted.
- **Charges that hurt everyone near.** Rejected: see D7.
- **A charge as something built.** Rejected: owner, footprint and a saved record for a thing that lives three seconds.

## Consequences

- The ground of mines changes once more, so this lands with the new worlds that ADR-227 needs.
- Charges make mining faster, not richer: ore in a mine is finite. In the underworld the price of a charge keeps it in bounds, and `Carbon.BalanceSim` gets rows for both, since it sees neither today.
- Work goes in three parts: prompts 465 (rocks), 466 (charges) and 467 (walls).
