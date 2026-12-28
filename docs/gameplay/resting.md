# Resting

The rest key (`GameAction.Rest`, T unless rebound) rests and gets up again. The decisions are in [ADR-018](../adr/ADR-018-rest-need-sleep-and-sit.md) and [ADR-206](../adr/ADR-206-asleep-in-the-bed.md); the numbers are in `resources/config/needs.json`.

## In a bed

- Within `bedReachTiles` of either tile of a bed the bed says which key lies down. The same rule (`BedSearch`) decides on the server.
- The sleeper is shown in the bed, head on the pillow, under the blanket, as they are to everyone who sees them. The character itself keeps the place where the key was pressed: a blow lands there, and getting up leaves them there.
- One bed holds one sleeper. A taken bed is passed over for a free one in reach; with none free the key sits down, and the bed says someone is lying in it.
- A bed under a roof is comfortable and rests faster; a [sleep until dawn](../adr/ADR-200-the-world-keeps-its-hour.md) has rules of its own.

## Without a bed

The key sits down where the player stands. Sitting rests slowly, and others see it too.

## What ends a rest

Getting up with the key, a step, an attack or any other work, a blow, death, the bed being broken, and leaving the world. Nobody rests in the tower or a rift, nor swimming, sailing, riding or flying.
