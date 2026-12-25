# Waystones, crypt chests and shrines

The design and its reasons are in [ADR-126](adr/ADR-126-waystone-choice-crypt-refill-and-shrines.md).

## Waystones

- Use your own waystone to see where it can take you: your waystones of every world (at most 32), your home bed and
  Skyhaven. The list shows the world and biome of each, and the distance and compass bearing of those in your world.
- Choose one to travel. You must still be in reach of the stone you used, the destination must still be yours and
  standing, and you cannot leave from combat or a duel.
- The window also names the stone you used: at most 24 lower case letters and digits, checked by the chat word
  filter. Only its owner can rename it; an empty name clears it.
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
