# Farming

Build a plot, plant a seed, keep it watered, harvest. Decided by [ADR-103](../adr/ADR-103-farming.md). Rules live in `resources/config/farming.json`, which the client also reads; harvest odds live in `resources/config/farming_odds.json`, which the server never sends.

## Plots

- The farm plot is a structure built with the Builder's Hammer from wood (`structures.json`), only in the Overworld and only on farm soil: lush plains, ancient forest, savanna, blossom woods, tropical jungle and misty swamp.
- One character owns at most `farming.json:plotLimit` plots, blueprints included. Refusals arrive as a system notice.
- Who may build or open a chest may tend the plot: the owner and everyone the owner granted build permission. There is no automatic guild permission.
- A plot can be walked on. Demolishing it removes the crop with it.
- A plot broken in a [defence battle](base-defence.md) keeps its crop, grown time and watered-until time while it waits to be rebuilt ([ADR-113](../adr/ADR-113-farm-plots-in-a-defence-battle.md)). It does not grow, nobody can tend it, and it still counts toward the limit. A server restart in the middle of the battle gives the same result. If the tile has been taken and the plot cannot be rebuilt, the crop is lost.
- A plot broken or demolished outside a battle loses its crop.

## Actions

All use `GameAction.Interact` on a plot within builder reach, and depend on the held item.

| Held | Plot | Action |
| :--- | :--- | :--- |
| anything | ripe | harvest |
| a seed | empty | plant |
| watering can with water | dry | water |
| watering can | a water tile | fill it |
| hoe | has a crop | clear |

The durability of a can is its water (`items.json`), so it is filled at water and never repaired (`notRepairable` in `repair.json`).

Holding the key repeats a plant, water or harvest on the next plot in reach, no faster than `FarmRepeat.IntervalSeconds`, each after the server answered the last. It never clears, and a refusal ends it.

The plot under the cursor, else the nearest one, shows the minutes to harvest and of water left, or that it has stopped and why.

## Sprinklers

Decided by [ADR-125](../adr/ADR-125-sprinklers-and-bedroom-rest.md).

A `sprinkler` waters the square of tiles around it, a `steel_sprinkler` a wider one (`farming.json:sprinklerRadius`, `farming.json:steelSprinklerRadius`). Their costs are in `structures.json`.

- Built with the Builder's Hammer, only in the Overworld and only on farm soil. One character owns at most `farming.json:sprinklerLimit`, both kinds together, blueprints included.
- It waters the plots of its owner and of everyone its owner granted build permission. Withdrawing the permission stops it at once.
- A plot it covers counts as watered for as long as the finished sprinkler stands, with the owner away or the chunk unloaded. Building, demolishing or breaking one keeps the growth up to that moment. A blueprint waters nothing.
- A sprinkled plot cannot be hand watered, so the can keeps its water.
- It does not plant or harvest.

## Crops

`farming.json:crops` lists the crops, each with its seed and growing time. Some wild plants also give a seed (`props.json`).

The food provisioner stocks seeds, the watering can and the hoe, though not every stock has all of them (`traders.json:profiles`); the can can also be crafted. A harvest gives some of the crop (`farming_odds.json:produceMin` to `farming_odds.json:produceMax`) and a seed, sometimes a second one (`farming_odds.json:bonusSeedPercent`). A bag that cannot take both keeps the crop on the plot.

## Water and time

- Growth is worked out from saved UTC times when somebody looks at the plot, so it costs the tick nothing and goes on while the owner is away.
- One watering lasts `farming.json:waterSeconds`. Dry soil stops the growth; a crop never dies.
- A [sprinkler](#sprinklers) keeps the plots around it watered all the time.
- Rain and storms water plots that have no roof, only while they last. Plots follow the weather schedule of [ADR-091](../adr/ADR-091-weather-with-gameplay-effect.md); weather set with `/weather` does not change them.

## Cooking and alchemy

`recipes.json` turns the crops into bread, dishes and the moonflower elixir.

## Gold limit

Selling what `farming.json:plotLimit` plots grow, raw or cooked, earns only a part of what hunting earns over the same time. `FarmingEconomyTests` sets that share and checks it against the shipped prices.

## Saving

Table `farm_plots`. Plots, the chunks that hold their structures and the characters' bags are saved in one transaction.

A harvest is saved at once, and after that harvest saves start at most once a second, each carrying every harvest since the last one. A guild vault, auction or mail commit that writes the harvester's bag waits for that save first, and is refused if it fails.

A character who leaves the Overworld while plots are unsaved is saved with them. If that save fails, no other world saves the character until a later Overworld flush has committed both; meanwhile their bag is locked and they cannot change world again.

## The field on screen

Plots side by side are one field: the furrows run from tile to tile, and a ragged rim stands only where the field ends. Wet earth is dark as a whole; in the last minute of a plot's water only its middle stays dark, so a plot that needs the can is seen before it stops growing. Rain and a sprinkler keep the whole plot dark.

Each crop has its own picture, told apart even in solid black, and it changes at each half of a growth stage (`FarmingRules.RipeStage`): seed mounds, a sprout, a young plant, the young plant a cell taller, a grown one with its flower or unripe fruit, taller again, and ripe. A gust leans the heads of the plants one cell. A sprinkler lights short arcs of drops from the head outward. On the Low preset the field stands still.

![Every crop as it grows, in sun](../screenshots/world/farm-sun.png)
![The same field in rain](../screenshots/world/farm-rain.png)
![A sprinkler left of the field and a steel sprinkler right of it, spraying](../screenshots/world/farm-sprinklers.png)
