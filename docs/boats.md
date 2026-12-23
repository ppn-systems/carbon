# Boats

Hold a boat on the hotbar and walk into water from shallow depth down: you are on board. Decided by [ADR-094](adr/ADR-094-boats.md).

## The two boats

| Item | Speed (walking = 1) | Durability | Craft (workbench) |
| :--- | :--- | :--- | :--- |
| Wooden Boat (403) | 1.2 | 120 | recipe 204, level 5: 20 wood logs, 6 rope |
| Sailing Boat (404) | 1.6 | 300 | recipe 205, level 20: 30 wood planks, 10 rope, 8 cloth, 4 steel ingots |

Speeds are `boatSpeed` in `resources/config/items.json`; wear is `boatWear` in `resources/config/water.json`.

## On board

- The speed is the same at every depth from shallow to abyss. Shore tiles, land, bridges and piers do not float a boat: there the player walks or wades.
- No sprint, no jump, no attacks or skills. No stamina or oxygen is used.
- Choosing another hotbar slot puts the player in the water where they are. A boat in the bag does nothing.
- Cliffs and walls block a boat as they block a swimmer.

## Wear

A hit that lands takes 5 durability, and every full minute under way takes 1. At 0 the boat breaks ([ADR-035](adr/ADR-035-items-break-at-zero-durability.md)) and its sailor is left swimming. Boats are repaired like other tools.

## Authority and prediction

The server derives "on board" from its own selected slot and the depth under the player; no packet claims it. Client prediction derives the same from the same two facts and records the held boat with each predicted tick, so a replay sails as the original did. No wire change.

A hotbar change travels by TCP and movement by UDP. If the change reaches the server one input late, the position is corrected once, by about 3–6 world units.

Other players see the boat from the held item already replicated with each player.

## Out of scope

Passengers, cargo, boats left on the water, and fighting from a boat.
