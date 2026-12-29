# Hot springs

Steaming pools in frozen tundra and on alpine peaks ([ADR-213](../adr/ADR-213-warm-water-in-the-snow.md)).

![A bather in a hot spring](../screenshots/392-warm-water-in-the-snow/bather.png)

![A hot spring at night](../screenshots/392-warm-water-in-the-snow/night.png)

## What a soak gives

Wade in from the open south side and stand still for ten seconds. A step or a blow starts the count again. Then:

- you are fully rested,
- frostbite is gone,
- and you take **Spring Warmth**: stamina recovers 1.2 times as fast for 15 minutes, also after signing out.

Spring Warmth and the Shrine of Vigor's blessing replace each other. Several can bathe at once, as often as they like.

A bed is still the place to get **Rested**, to make a home and to sleep until morning.

## The pool

It is not water: nothing can be fished from it and nobody swims in it. Its lantern keeps monsters from appearing beside
it. One that is already after you follows you in.

## Finding one

A spring you have seen is marked on the map and listed in its legend. An administrator finds the nearest with
`/locate hotspring`.

## Settings

Where they stand is set by the constants of `SpringSites` in `engine/Carbon.Maps/Landmarks/Places/`; the warmth is
`thermal_ease` in `resources/config/status_effects.json`.
