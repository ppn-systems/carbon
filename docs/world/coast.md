# The coast

Lighthouses stand on the sand at the sea, each with a pier and an old angler on it
([ADR-210](../adr/ADR-210-a-light-on-the-shore.md)).

![A lighthouse, its pier and the drying net by day](../screenshots/389-a-light-on-the-shore/lighthouse_day.png)

![A lighthouse and its pier by night](../screenshots/389-a-light-on-the-shore/lighthouse_night.png)

## What is there

- **The tower.** At night and in bad weather its lamp turns a soft beam over land and water. Monsters do not appear
  close to the tower; the beam itself keeps nothing away. `Low` draws a still glow and no beam, `ReduceFlashes` turns
  the beam slowly and `ReduceMotion` holds it.
- **The pier.** Planks on posts, walked like a bridge. A boat is boarded from its end ([boats](boats.md)). It has no
  rail: stepping off a side is stepping into the water, and a swimmer climbs out at the shore or back onto the planks.
- **The old angler.** He stands near the end and cannot be harmed. He buys every fish, the things of the water and
  what a line brings up by mistake ([fishing](fishing.md)), and sells bait, rope, cloth, planks and the first two rods.
  He pays no less than a village trader does.
- Nothing there can be broken, built over or taken down.

## Finding one

A lighthouse you have seen is marked on the map and listed in its legend. An administrator finds the nearest with
`/locate lighthouse`.

![A part of one world with its lone places marked: white for a lighthouse, purple for an inn](../screenshots/389-a-light-on-the-shore/coast_map_1337.png)

## Settings

Where they stand is set by the constants of `LighthouseSites` and the shape of a pier by those of `LighthousePlan`, both
in `engine/Carbon.Maps/Landmarks/Places/`. What the angler buys and sells is the profile `angler` in
`resources/config/traders.json`.
