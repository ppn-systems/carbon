# Charges

A charge is thrown, burns and goes off: it opens rock and ore without a pickaxe, and it hurts
([ADR-228](../adr/ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md)).

Charges are crafted at the alchemy table (`recipes.json`); no merchant stocks them, and the ore broker buys them back. What each one does stands in
`items.json` under `charge`: how long it burns, how far it is thrown, how wide it blasts, the durability it takes from
rock, the harvest tier it breaks, its blow on a monster and the share of full health it takes from the thrower.

## Throwing

Use the charge in the hand. It flies to the point aimed at, or as far as it can be thrown; aimed at your own feet it
is laid down, and a wall in the way stops it short. Everyone who sees it is shown the circle it will blast. One player has one charge burning at a time, and
one charge does not light another. The one at a time is counted in each world by itself. A charge stays in the hand in a town, a duel, a guild war, the tower and a rift,
and taking one in hand leaves the saddle or the boat. The client says why before it sends anything: `ItemUseRules.Refusal` holds its list, and
the server decides by its own in `ChargeThrow`. Throwing ends
rest and protection, as any blow does.

## The blast

- **Rock, ore and great rocks** in reach whose harvest tier the charge has are struck once and give their yield, as to a pick, up to
  `BlastRocks.MostRocks`, nearest first. A starfall vein stands, a motherlode loses at most half a stage, and trees,
  crops, chests, the ground and everything built stay as they are, whoever owns them.
- **Monsters** in sight of the blast take it as a blow of the thrower, who gets the credit and the loot. A wall
  shields a monster, but not the rock behind it, which breaks like any in reach.
- **The thrower** in reach loses a share of full health, which can kill. No other player, villager or pet is hurt,
  and neither is a thrower who is protected or in creative mode.
- A thrower who has left the world, or is dead when it goes off, breaks rock, but nobody is hurt or credited, and a
  motherlode stands. One whom the blast itself kills keeps the credit for all of it.

A lit charge is not saved with the world.

## Pictures

The icons:

![The three charges in the bag](../screenshots/466-charges/icons.png)

A throw on its way:

![A charge in the air, with the circle it will blast](../screenshots/466-charges/throw.png)

Small, iron and ember charge from the ground to the smoke, by day and in a mine:

![The three blasts by day](../screenshots/466-charges/day.png)

![The three blasts in a mine](../screenshots/466-charges/mine.png)
