# Mounts

Hold a mount on the hotbar and stand on dry land: you are riding. Decided by [ADR-105](../adr/ADR-105-mounts.md).

## The three mounts

| Item | Speed (walking = 1) | Durability | How to get it |
| :--- | :--- | :--- | :--- |
| Brown Horse (440) | 1.85 | 300 | 5,000 gold, always in the General Trader's stock |
| Grey Wolf (441) | 2.0 | 500 | workbench recipe 215, level 20: 300 wolf pelts, 170 steel ingots, 120 leather, 40 rope |
| Forest Stag (442) | 2.15 | 800 | workbench recipe 216, level 35: 6 rootwarden hearts, 90 heartwood, 80 silverthorn ingots, 30 rope |

Sprinting is 1.67. Speeds are `mountSpeed` in `resources/config/items.json`. Slow ground (swamp, desert, snow) slows a mount and a road speeds it up, as for walking. Walking bonuses and slows apply too.

In the economy tests' grind model a level 20–34 player earns the horse in about 7 hours, the wolf in about 8 and the stag in about 16.

## In the saddle

- No stamina is used. No sprint, no attacks, skills or harvesting. Jumping and picking up loot work.
- To eat, select the food: you step off while it is in your hand.
- Choosing another hotbar slot dismounts. A mount in the bag does nothing.

## Thrown

A hit that lands throws the rider: **Unsaddled** for 6 seconds, at normal speed. Each new hit restarts the 6 seconds. Every landed hit gives Unsaddled to a player who carries a mount anywhere in the hotbar or the bag, riding or not, so switching to a weapon before the hit does not skip the 6 seconds. A player without a mount gets no status. Damage over time does not count as a hit.

## Where not

Water (the shore included), caverns, the challenge tower, every other dungeon world, the guild war field and duels.

## Wear

Every full minute under way takes 1 durability; standing still takes none. At 0 the mount is gone ([ADR-035](../adr/ADR-035-items-break-at-zero-durability.md)). Mounts are repaired with leather.

## Authority and prediction

The server derives "riding" from its own selected slot, the ground under the player and their status effects. Client prediction derives the same and records the mount with each predicted tick. When the unsaddled status arrives, some ticks after the hit, the client replays the unacknowledged ticks at walking speed, so the position is corrected once and the correction is smoothed. No new packet or opcode.

Other players see the mount from the held item already replicated with each player; an `Unsaddled` bit in the visual effect mask draws a thrown rider on foot.

## Art and motion

Each animal is art: `resources/art/mounts/catalog.cvg.json` names its item, its two rigs (one behind the rider, one in front), the seat for each view and its shadow. The [modding guide](../modding/README.md#adding-a-mount) says how to add one.

The rider sits astride and both show the same side. The animal gallops above 182 units a second, sinks as it starts, braces as it stops and kicks up dust; standing it flicks an ear, swings its tail, blinks and after 6 seconds grazes (the wolf pants). Getting on is a hop, getting off the way back, and a thrown rider lands in a sitting pose while the animal rears and runs off. With Reduce Motion these are a short fade, and a standing animal holds still.

## Captures

Real client, Vietnamese (`tools/screenshots/capture.sh --lang vi <dir> '^mount_'`):
[horse](../screenshots/world/mount-horse.png) · [wolf](../screenshots/world/mount-wolf.png) · [stag](../screenshots/world/mount-stag.png) · [another player on a stag](../screenshots/world/mount-remote.png).

## Out of scope

Fighting from the saddle, passengers, and mounts that stand in the world.
