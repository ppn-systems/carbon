# Boats

Hold a boat on the hotbar and walk into water from shallow depth down: you are on board. Decided by [ADR-094](../adr/ADR-094-boats.md).

## The boats

The Wooden Boat and the Sailing Boat are crafted at the workbench (`recipes.json`). The Sailing Boat is faster and lasts longer, and needs a higher level. Speeds are `items.json:items.boatSpeed` (walking is 1); wear is `water.json:boatWear`.

## On board

- The speed is the same at every depth from shallow to abyss. Shore tiles, land, bridges and piers do not float a boat: there the player walks or wades.
- No sprint, no jump, no attacks or skills. No stamina or oxygen is used.
- Breath comes back on board, but slowly above deep or abyss water: 2 seconds of breath a second, against 10 elsewhere (water.json, [ADR-211](../adr/ADR-211-what-the-sea-took.md) D6).
- Choosing another hotbar slot puts the player in the water where they are. A boat in the bag does nothing.
- Cliffs and walls block a boat as they block a swimmer.

## What one sees

A boat is art like a mount ([ADR-094](../adr/ADR-094-boats.md)): `resources/art/boats/catalog.cvg.json` lists, by item id, a rig behind the sailor and a rig before them, three views, the sailor's place, the length and beam, the shadow, and `drive` = `oars` or `sail`. What is a boat is asked from the item (`boatSpeed`), what it looks like from the catalogue. Every item with `boatSpeed` needs an entry and every file in the folder needs one (`tools/audit/art_entries.py`).

- The sailor stands aft, hidden to the knee by the near side, with both hands on the oars (`row`) or one on the tiller (`steer`). The held item is not drawn on board. The nameplate follows the sailor's place in the hull.
- The mast's depth decides whether the sail is drawn before or after the sailor.
- Oars stroke once every `BoatStroke.Length` travelled, blades wet for the first part of it (`BoatStroke.InWater`). The sail has three pictures, chosen by speed and gust.
- At rest the hull bobs and throws a broken ring; under way the bow lifts; starting dips the stern; a turn heels away from it. Boarding takes `BoatBoarding.Seconds`.
- The wake stays on the water where the boat was, starts as wide as the hull, spreads at `WakeFoam.OpeningDegrees` and is gone after `BoatWake.Seconds`.
- Reduce Motion stops bob, heel, hop and stroke, and a wake fades where it lies. Of many boats, only the nearest (`BoatWake.Boats`) leave a wake. Low draws the hull and one picture of sail and oars, without foam or wake.

The code is in `desktop/Carbon.Desktop.Rendering/World/Boats/`; other players' boats take the same path as one's own. `tools/screenshots/filmstrip.sh` draws `boats_wood.png` and `boats_sail.png`.

## Wear

A hit that lands takes `water.json:boatWear.perHit` durability, and every full minute under way takes `water.json:boatWear.perMovingMinute`. At 0 the boat breaks ([ADR-035](../adr/ADR-035-items-break-at-zero-durability.md)) and its sailor is left swimming. Boats are repaired like other tools.

## Authority and prediction

The server derives "on board" from its own selected slot and the depth under the player; no packet claims it. Client prediction derives the same from the same two facts and records the held boat with each predicted tick, so a replay sails as the original did. No wire change.

A hotbar change travels by TCP and movement by UDP. If the change reaches the server one input late, the position is corrected once, by about 3–6 world units.

Other players see the boat from the held item already replicated with each player.

## Out of scope

Passengers, cargo, boats left on the water, and fighting from a boat.
