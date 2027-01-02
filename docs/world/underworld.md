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

## For operators

The underworld is a row of `worlds.json` with the surface's seed, frequency and tile size. Every mine gained a shaft and lost the props on the way to it: **a new world is needed** for this change.
