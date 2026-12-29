# Wayfarer inns

Lone houses in volcanic ashland, on alpine peaks and in the red mesa, where villages are few or none
([ADR-212](../adr/ADR-212-an-inn-in-the-wild.md)).

![An inn on alpine peaks by day](../screenshots/391-an-inn-in-the-wild/inn_peaks_day.png)

![Inside an inn: the beds, the counter and the hearth](../screenshots/391-an-inn-in-the-wild/inn_inside.png)

## What an inn gives

- **A roof and a bed.** Walk in and sleep in a free bed. It is sleep under a roof, and it costs nothing. The bed does
  not become home: the recall scroll still takes you to your own.
- **A trader behind the counter.** The innkeeper sells warm food, bread, torches, bandages and small healing potions.
  He buys food, fish, game, hides, plants, wood, stone, fuel and cloth, but no gear, gems or tomes, and pays less than a
  village trader would.
- **A board by the porch.** It points to the nearest village and the nearest cave mouth, with the direction and the
  distance. A village you have not seen is only "a village". Reading it adds nothing to your map.
- **A fire.** It keeps monsters from appearing beside it. One that is already after you follows you there.

![The board of an inn](../screenshots/391-an-inn-in-the-wild/inn_board_en.png)

## Finding one

An inn you have seen is marked on the map and listed in its legend. An administrator finds the nearest with
`/locate inn`.

## Settings

Where they stand is set by the constants of `InnSites` in `engine/Carbon.Maps/Landmarks/Places/`. What the innkeeper
sells is the profile `innkeeper` in `resources/config/traders.json`.
