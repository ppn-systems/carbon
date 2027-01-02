# The underworld

A second depth under the mines, the world `underworld`. Decided by [ADR-227](../adr/ADR-227-a-world-under-the-mines.md).

## Ways down and up

Every mine has one deep shaft, in the farthest of its caverns that has room for it. It comes out at an ascent on the same tile of the underworld, and that ascent leads back up into its mine. The ground around both is closed to building, and no monster appears near either.

Who comes up into a mine has that mine's mouth as their place on the surface. Who logs in beside a shaft or an ascent is where they left. The map and the radar mark both once seen, and the arrow at the rim of the underworld points to the nearest ascent. The explored maps of the mines and of the underworld are two.

## Four regions

| Region | What it is |
| :--- | :--- |
| Glowcap Forest | caps as tall as houses over damp ground |
| Sunless Shore | wide black water, drowned pillars, reeds that shine |
| Crystal Forest | crystal trunks with narrow ways between them |
| Sea of Fire | black glass and lakes of lava, which nobody can cross |

The ground is the same for everyone and for every run: it grows from the surface's seed, cell by cell, and the ways of neighbouring cells join. Every ascent can be walked to from every other. Background workers prepare the cells ahead of walkers, so that a tick meets no cell that is not made.

No monsters live there yet (`spawning.json:underworld.monsters` is `false`).

## What can be gathered

Veins stand openly on the floor and along the walls, never on a way, in small groups of two to four with empty ground between them. For an area they are thinner than in a mine, about half, since the underworld has no edge: the layout allows no more than 16 in a window of 32 by 18 tiles, and the worlds the tests sample show no more than 10. Ordinary ore veins are always the most of them, and the rocks a mine holds are not among them. Their ores are those of the mine row that answers to the region (Glowcap Forest the bog mine, Sunless Shore the stone mine, Crystal Forest the frost mine, Sea of Fire the ember mine), by the tier of the tile, so the ground near the start holds nothing better than a mine near the start does. Starfall ore appears in the far band as it does above. The tools of the surface work every vein.

| Region | Its own material | Also |
| :--- | :--- | :--- |
| Glowcap Forest | lumen cap, from glowcap beds | |
| Sunless Shore | black pearl, from pearl clams | |
| Crystal Forest | resonant shard, from singing veins | many rough gems, from geode boulders, none near the start |
| Sea of Fire | slagheart, from slagheart veins | |

Two fish live in the lakes of the first three regions: the blindfin and the pale eel. The materials and fish go into food, potions, a lantern that gives more light, a salve against burning, and two accessories of tiers 5 and 6. Each accessory also asks for ore of its own tier, which the ground near the start does not hold.

The share of a vein that is a region's own material or a geode grows with the tier of the tile (`UnderworldVeins`). By sale value, an hour at the veins below is worth about an hour on the surface for a hero who fits the monsters there, and no less than 0.9 of one; what is made of the region's own material, and the stronger creatures, come on top. The balance simulation checks it ([the report](../balance/balance-report.md)) and says what it measures and what it assumes.

## Pictures

Captured from play on seed 1337 (`tools/screenshots/scenarios.txt`).

![The shaft of a stone mine](../screenshots/459-the-way-further-down/shaft_stone.jpg)

![The shaft of a frost mine](../screenshots/459-the-way-further-down/shaft_frost.jpg)

![The shaft of a sand mine](../screenshots/459-the-way-further-down/shaft_sand.jpg)

![The shaft of a bog mine](../screenshots/459-the-way-further-down/shaft_bog.jpg)

![The shaft of an ember mine](../screenshots/459-the-way-further-down/shaft_ember.jpg)

![An ascent](../screenshots/459-the-way-further-down/ascent_stone.jpg)

![Glowcap Forest](../screenshots/459-the-way-further-down/below_glowcap.jpg)

![Sunless Shore](../screenshots/459-the-way-further-down/below_shore.jpg)

![Crystal Forest](../screenshots/459-the-way-further-down/below_crystal.jpg)

![Sea of Fire](../screenshots/459-the-way-further-down/below_fire.jpg)

![A lake of lava](../screenshots/459-the-way-further-down/below_lava.jpg)

![The map of the underworld](../screenshots/459-the-way-further-down/below_map.jpg)

![Veins in the Glowcap Forest](../screenshots/470-what-the-deep-gives/veins_glowcap.jpg)

![Veins on the Sunless Shore](../screenshots/470-what-the-deep-gives/veins_shore.jpg)

![Veins in the Crystal Forest](../screenshots/470-what-the-deep-gives/veins_crystal.jpg)

![Veins at the Sea of Fire](../screenshots/470-what-the-deep-gives/veins_fire.jpg)

![The new items above, items there were below](../screenshots/470-what-the-deep-gives/icons.jpg)

## For operators

The underworld is a row of `worlds.json` with the surface's seed, frequency and tile size. Every mine gained a shaft and lost the props on the way to it: **a new world is needed** for this change.
