# Waystones, crypt chests and shrines

The design and its reasons are in [ADR-126](../adr/ADR-126-waystone-choice-crypt-refill-and-shrines.md); the home bed and the
place of arrival in [ADR-139](../adr/ADR-139-home-is-where-you-slept.md); the time a journey takes and the way back in
[ADR-187](../adr/ADR-187-a-journey-takes-time.md).

## Journeys by hand

- A journey is prepared before it starts: 5 seconds by waystone or recall scroll, 2 seconds by balloon
  (`journeys` in `resources/config/worlds.json`). The traveller stands in a ring of runes under a cast bar.
- Moving, any blow or damage, attacking, using an item, building, mounting, a duel, death, the stone or balloon going
  away and leaving break it. A broken preparation costs nothing.
- None of the three begins, or starts, in a fight.
- After a journey by waystone or scroll the traveller is weary of travel for 3 minutes (`travel_weary`) and can use
  neither. The wait is kept through signing out and death. The balloon neither gives it nor asks.
- Skyhaven is entered beside the balloon dock. The balloon down, and only that, leads back to where the traveller came
  up: beside the stone or balloon used, the spot the scroll was read on, or the cave mouth used from the caverns.
  With no free tile there they land beside the balloon at the spawn.

## Balloons in the wild

- Besides the dock and the balloon by the spawn, balloons stand moored out in the overworld: at most one a cell of 1152
  tiles, at least 600 tiles from each other and from the spawn, outside every village, on a flat dry pad under open sky
  that one can walk to. From a random spot on land the median way to one is 400 to 500 tiles, and about one cell in a
  hundred has none. They come from the public seed (ADR-187 D10 to D13); players never build one.
- Each has a small camp: mooring posts, two lanterns, crates, rope and a windsock. Nothing grows in it, nothing can be
  built in it (6 tiles each way), and nothing harms the balloon. No one trades there and it gives no safety.
- A balloon is boarded as the one at the spawn is, and the flight down from Skyhaven returns to the one boarded.
- The maps mark it only once it has been seen.
- The generator's version is 2: a new world is needed. A server refuses a database another version wrote (ADR-175 D1).

## Waystones

- Use your own waystone to see where it can take you: your waystones of every world (at most 32), your home bed and
  Skyhaven. The list shows the world and biome of each, and the distance and compass bearing of those in your world.
- Choose one to travel. You must still be in reach of the stone you used, the destination must still be yours and
  standing, and you cannot leave from combat, a duel or while weary of travel.
- The window also names the stone you used: at most 24 lower case letters and digits, checked by the chat word
  filter. Only its owner can rename it; an empty name clears it.
- Your home bed is the one you slept in last: your own, or one in the house of a player who gave you the right to it. It
  is saved with your character, and you are told when it changes. When it is gone or the right is taken back, home is your own bed with the lowest world,
  row and column.
- A traveller to a bed or a waystone arrives on the nearest free tile beside it that no wall, door, rock or step in
  height parts from it, at most three tiles away ([ADR-174](../adr/ADR-174-what-the-hand-reaches.md)). With no such tile they arrive in Skyhaven.
- The home recall scroll goes to the home bed, or else to a waystone, or else to Skyhaven. It stays in the bag while
  the character cannot travel (a commit holds it, another world still owes its save, a duel or a guild war), and comes
  back, to the bag or to the player's feet as their own, when the journey is refused after it was read. Either way the player is told why.

## Crypt chests

- When the crypt warden dies, the chest it guards fills again if it is empty and `cryptRefillHours`
  (`resources/config/treasure.json`) passed since it was last filled.
- A chest that holds anything is left alone, and nothing can be put into a crypt chest.
- Players within 30 tiles are told.

## Shrines

- Interact with an ancient shrine to pray. The prayer takes 2 seconds; moving or being hurt breaks it. Nobody prays in a duel: it is refused from the countdown on, and a prayer under way when a duel is accepted ends without cost.
- The blessing lasts 10 minutes and depends on the land around the shrine. A new one replaces the old one.

  | Land | Blessing |
  | :--- | :--- |
  | Forest, blossom woods, jungle | Harvest yield +15% |
  | Plains, savanna, sand, red mesa | Movement speed x1.06 |
  | Tundra, peaks | Stamina regeneration x1.3 |
  | Swamp, caverns, volcanic ash | Night vision |

- Each shrine answers once per UTC day, and a character can use at most 3 a day. A shrine you used today is shaded.

The blessings and the two limits are in `resources/config/status_effects.json`.
