# ADR-164: Shots and spells one can tell apart

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner)
- **Scope**: `desktop/`, `resources/config/monsters.json`, `resources/config/skills.json`
- **Amends**: [ADR-036](ADR-036-status-effect-levels-and-monster-effect-abilities.md) D10

## Context

Every shot was an arrow or a purple orb, whoever threw it: a monster's bolt could not be told from the hero's own, and the colour of a danger zone said nothing about what would fall on it. Fire, frost and venom each had several copies of their colours. The packet of a shot carries one number and no owner.

## Decision

- **D1: One palette of elements.** `Plain`, `Fire`, `Frost`, `Storm`, `Venom`, `Dark`, `Arcane`, `Earth`, `Water` and `Life` each have a rim, a middle and a core, written once (`ElementInks`). Shots, zones, bursts, casting hands, signs on a body and monster spells read it. Status effects keep their own hues, and neighbours differ in lightness.
- **D2: A table of shots.** The number on the wire names a form, an element and a size. Heroes keep 1, 2, 3, 4 and 6; monsters have 10 to 24; 5 is gone. A heavy shot is about half as large again. The table stands once, in [combat-animation.md](../art/combat-animation.md#312-shots).
- **D3: Whose shot it is shows.** A hero's shot has a dark outline and a whole tail. A monster's has a red leading edge and a broken tail. The client reads the side from the number (10 and above is a monster's), in one place (`ShotSide`). A monster's plain shot (10, 11, 13) also has a faint warm light of its own (radius 24, intensity 0.25), so that it can be dodged by night; a hero's plain arrow has none. Quiet settings take it away as they take every light.
- **D4: A shot ends in a burst.** Where a shot the client saw is gone, three steps of about 0.2 s burst in its element. The client remembers up to 64 shots; a new world or a reconnect empties the memory without a burst.
- **D5: A zone takes the colour of its sheet.** A danger zone, the strike's burst and the casting hands take the element of the attack's sheet (`SheetElements`). An attack without a sheet, or with a plain impact, keeps the colour of its way of striking. This replaces the tint from the monster's first effect.

## Alternatives considered

- An owner field in the shot packet: a wire change for something the number can say. A later decision may replace the number rule.
- A colour per monster in config: a second source that could disagree with the sheet.

## Consequences

- A mod's shot number without a row flies as the hunting arrow (below 10) or the trapper's bolt.
- A hero's skill can use numbers 1 to 9 only.
