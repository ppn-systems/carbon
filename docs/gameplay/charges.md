# Charges

A charge is set down, burns and goes off: it opens rock and ore without a pickaxe, and it hurts
([ADR-228](../adr/ADR-228-rocks-that-keep-a-secret-and-charges-that-open-them.md),
[ADR-229](../adr/ADR-229-charges-are-set-down.md)).

Charges are crafted at the alchemy table (`recipes.json`); no merchant stocks them, and the ore broker buys them back. What each one does stands in
`items.json` under `charge`: how long it burns, how far from the hero it can be set down, how wide it blasts, the durability it takes from
rock, the harvest tier it breaks, its blow on a monster and the share of full health it takes from the one who set it.

## Setting one down

Use the charge in the hand on a tile, as a seed is sown. The tile may be at most `setDownTiles` from the hero (two, for
all three), must be ground a hero can stand on, and nothing solid may lie between; `ChargeSpotRule` judges it for the
client and the server alike. The server allows half a tile more (`StepSlackTiles`), so that a step between the press and
the tick that takes it does not refuse a tile shown as free. Shallow water counts as ground, and a monster, a hero or a villager on the tile does not
take it. While the charge is in the hand, the aimed tile shows it faintly with the circle it will blast, in the other
colours where it cannot be set. A press there says why and sends nothing.

Everyone who sees a lit charge is shown the circle it will blast. One player has one charge burning at a time, and one
charge does not light another. The one at a time is counted in each world by itself. A charge stays in the hand in a
town, a duel, a guild war, the tower and a rift, and taking one in hand leaves the saddle or the boat. The client says
why before it sends anything: `ItemUseRules.Refusal` holds its list, and the server decides by its own in
`ChargeSetDown`. Setting one down ends rest and protection, as any blow does.

## The blast

- **Rock, ore and great rocks** in reach whose harvest tier the charge has are struck once and give their yield, as to a pick, up to
  `BlastRocks.MostRocks`, nearest first. A starfall vein stands, a motherlode loses at most half a stage, and trees,
  crops, chests, the ground and everything built stay as they are, whoever owns them.
- **Monsters** in sight of the blast take it as a blow of the one who set it, who gets the credit and the loot. A wall
  shields a monster, but not the rock behind it, which breaks like any in reach.
- **The one who set it**, if in reach, loses a share of full health, which can kill. No other player, villager or pet
  is hurt, and neither is a hero who is protected or in creative mode.
- A hero who has left the world, or is dead when it goes off, breaks rock, but nobody is hurt or credited, and a
  motherlode stands. One whom the blast itself kills keeps the credit for all of it.

A lit charge is not saved with the world.

## Pictures

The icons:

![The three charges in the bag](../screenshots/466-charges/icons.png)

The tile aimed at, free and taken, by day and in a mine:

![The preview of a charge on a free and on a taken tile](../screenshots/469-charges-are-set-down/preview.png)

One charge: the hero aims, bends to set it down, walks off, and it goes off:

![A hero setting a charge down and walking off, then its blast and smoke](../screenshots/469-charges-are-set-down/set-down.png)

Small, iron and ember charge from the ground to the smoke, by day and in a mine:

![The three blasts by day](../screenshots/466-charges/day.png)

![The three blasts in a mine](../screenshots/466-charges/mine.png)
