# Wrecks and sunken temples

What lies in the deep sea and what it takes to open it. The decisions are in
[ADR-211](../adr/ADR-211-what-the-sea-took.md).

## Finding one

A wreck or a sunken temple lies in Deep water of the open sea, never in a river or a lake. From a boat it is a dark shape
under the surface with bubbles over it; a diver sees it clearly, lying half buried in a spread of sand and silt that runs
out into the water. Once seen it is marked on the World Map, and `/locate`
finds the nearest one by the names of `PlaceKind`. Boats and swimmers pass over and between its pieces.

## The guards

A watch of reef sirens and abyss eels, one of them a champion, rises when a player comes near and goes when all are far.
They do not follow far from their place, and a boat over them is attacked like a swimmer. They are weaker than the wild
ones of their ground, but they are several: draw them off one at a time, and come up before the air or the strength runs
out.
Their numbers are `treasure.json:seaPlaces`.

## The chest

The chest is shut while one guard lives and says so. When the last falls it opens to anyone, and the gold bursts out to
those at the place. It holds materials, pearls and rough gems of the table `sea_chest` in `loot.json`, and sometimes a
treasure map. After `treasure.json:seaPlaces.refillHours` the guards return, and their fall fills the chest again if it
was emptied.

## Breath

Sitting in a boat above Deep or Abyss water, breath comes back slowly (`water.json:oxygen.aboardDeepRefillPerSecond`); see
[boats](boats.md).
