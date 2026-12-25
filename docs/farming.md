# Farming

Build a plot, plant a seed, keep it watered, harvest. Decided by [ADR-103](adr/ADR-103-farming.md). Rules live in `resources/config/farming.json`, which the client also reads; harvest odds live in `resources/config/farming_odds.json`, which the server never sends.

## Plots

- The farm plot is a structure built with the Builder's Hammer from 2 wood logs, only in the Overworld and only on farm soil: lush plains, ancient forest, savanna, blossom woods, tropical jungle and misty swamp.
- One character owns at most 64 plots, blueprints included. Refusals arrive as a system notice.
- Who may build or open a chest may tend the plot: the owner and everyone the owner granted build permission. There is no automatic guild permission.
- A plot can be walked on. Demolishing it removes the crop with it.
- A plot broken in a [defence battle](base-defence.md) keeps its crop, grown time and watered-until time while it waits to be rebuilt ([ADR-113](adr/ADR-113-farm-plots-in-a-defence-battle.md)). It does not grow, nobody can tend it, and it still counts toward the 64. A server restart in the middle of the battle gives the same result. If the tile has been taken and the plot cannot be rebuilt, the crop is lost.
- A plot broken or demolished outside a battle loses its crop.

## Actions

All use the interact key on a plot within builder reach, and depend on the held item.

| Held | Plot | Action |
| :--- | :--- | :--- |
| anything | ripe | harvest |
| a seed | empty | plant |
| watering can with water | dry | water |
| watering can | a water tile | fill to 20 uses |
| hoe | has a crop | clear |

The durability of a can is its water, so it is filled at water and never repaired (`notRepairable` in `repair.json`).

Holding the key repeats a plant, water or harvest on the next plot in reach, at most four a second, each after the server answered the last. It never clears, and a refusal ends it.

The plot under the cursor, else the nearest one, shows the minutes to harvest and of water left, or that it has stopped and why.

## Sprinklers

Decided by [ADR-125](adr/ADR-125-sprinklers-and-bedroom-rest.md).

| Sprinkler | Costs | Waters |
| :--- | :--- | :--- |
| `sprinkler` | 2 iron ingots, 4 stone chunks, 1 rope | the 8 tiles around it |
| `steel_sprinkler` | 2 steel ingots, 1 mana crystal | the 5x5 around it |

- Built with the Builder's Hammer, only in the Overworld and only on farm soil. One character owns at most 8, blueprints included.
- It waters the plots of its owner and of everyone its owner granted build permission. Withdrawing the permission stops it at once.
- A plot it covers counts as watered for as long as the finished sprinkler stands, with the owner away or the chunk unloaded. Building, demolishing or breaking one keeps the growth up to that moment. A blueprint waters nothing.
- A sprinkled plot cannot be hand watered, so the can keeps its water.
- It does not plant or harvest. The reach and the limit are `sprinklerRadius`, `steelSprinklerRadius` and `sprinklerLimit` in `farming.json`.

## Crops

| Crop | Grows for | Seed | Seed also found on |
| :--- | :--- | :--- | :--- |
| Wheat | 20 min | `wheat_seed` | dune grass |
| Carrot | 25 min | `carrot_seed` | dry bush |
| Potato | 30 min | `potato_seed` | bush |
| Tomato | 40 min | `tomato_seed` | |
| Pumpkin | 60 min | `pumpkin_seed` | |
| Moonflower | 90 min | `moonflower_seed` | |

The food provisioner sells every seed, the watering can and the hoe; the can can also be crafted. A harvest gives 2 to 4 of the crop and 1 seed, with a 15 % chance of a second seed. A bag that cannot take both keeps the crop on the plot.

## Water and time

- Growth is worked out from saved UTC times when somebody looks at the plot, so it costs the tick nothing and goes on while the owner is away.
- One watering lasts 30 minutes. Dry soil stops the growth; a crop never dies.
- A [sprinkler](#sprinklers) keeps the plots around it watered all the time.
- Rain and storms water plots that have no roof, only while they last. Plots follow the weather schedule of [ADR-091](adr/ADR-091-weather-with-gameplay-effect.md); weather set with `/weather` does not change them.

## Cooking and alchemy

Recipes 207–214 use the crops: baked potato, vegetable salad, tomato soup, pumpkin soup, meat pie, farmhouse stew, moonflower elixir and the watering can. Bread takes 6 wheat.

## Gold limit

Selling what 64 plots grow, raw or cooked, earns at most 40 % of hunting at level 10 over the same time. `FarmingEconomyTests` checks it against the shipped prices.

## Saving

Table `farm_plots`. Plots, the chunks that hold their structures and the characters' bags are saved in one transaction.

A harvest is saved at once, and after that harvest saves start at most once a second, each carrying every harvest since the last one. A guild vault, auction or mail commit that writes the harvester's bag waits for that save first, and is refused if it fails.

A character who leaves the Overworld while plots are unsaved is saved with them. If that save fails, no other world saves the character until a later Overworld flush has committed both; meanwhile their bag is locked and they cannot change world again.

## The field on screen

Plots side by side are one field: the furrows run from tile to tile, and a ragged rim stands only where the field ends. Wet earth is dark as a whole; in the last minute of a plot's water only its middle stays dark, so a plot that needs the can is seen before it stops growing. Rain and a sprinkler keep the whole plot dark.

Each crop has its own picture, told apart even in solid black, and it changes every sixth of the growing time: seed mounds, a sprout, a young plant, the young plant a cell taller, a grown one with its flower or unripe fruit, taller again, and ripe. A gust leans the heads of the plants one cell. A sprinkler lights eight short arcs of drops from the head outward. On the Low preset the field stands still.

![Every crop at four stages, in sun](screenshots/farm_field_sun_vi.png)
![The same field in rain](screenshots/farm_field_rain_vi.png)
![A sprinkler left of the field and a steel sprinkler right of it, spraying](screenshots/farm_sprinklers_sun.png)
![Every picture of every crop, in colour and in solid black](screenshots/fields-that-grow/crops_all.jpg)
![Wet, drying and dry fields, a gust and the spray of a sprinkler](screenshots/fields-that-grow/fields_and_motion.jpg)
