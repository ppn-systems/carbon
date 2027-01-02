# Ruins below

What those left behind on the Night of the Cut Ropes built under the mines. Decided by [ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D12. The generator places them from the world seed (`UnderworldRuinSites`, `GreatTempleSites`); nothing is placed by hand.

## Where they are

A ruin lies beside a way, with the level floor round it reaching onto that way, so it is always walked to. No piece of it is built within 3 tiles of a way's middle line, although the floor of a way can reach farther than that. Homes, camps and small temples keep off lakes, pools of lava and the landings round the hubs; a great temple stands at its lair whatever is there. No vein, rock or other growth stands in a ruin or its yard. No monster is born within a ruin's walls, though one may walk in.

A ruin is marked on the map once its ground has been seen, each kind with its own mark, and `/locate lefthome`, `minerscamp`, `roottemple` or `greattemple` answers the nearest one below. The codex has a page for a home, a camp and the temples, filled once one has been seen.

![The four marks on the World Map, placed close together by the screenshot tool](../screenshots/462-ruins-and-fire/map-marks.png)

## Homes

Broken walls round what people left: furniture, a chest, and a carved stone with a few words that shows them to whoever stands near.

![A home with a carved stone](../screenshots/462-ruins-and-fire/home1.png)
![A home among red rock](../screenshots/462-ruins-and-fire/home2.png)
![A home with a rug](../screenshots/462-ruins-and-fire/home0.png)

## Miners' camps

No walls: a fire to rest and cook at, crates, a miner's cache and a carved stone.

![A camp beside its fire](../screenshots/462-ruins-and-fire/camp0.png)
![A camp with a broken pillar](../screenshots/462-ruins-and-fire/camp2.png)
![A camp among crystals](../screenshots/462-ruins-and-fire/camp1.png)

## Temples of the Root Fire

Broken walls round an altar, with torches, a chest and a carved stone.

![A temple with its colonnade](../screenshots/462-ruins-and-fire/temple0.png)
![A temple with an altar between torches](../screenshots/462-ruins-and-fire/temple1.png)
![A temple among crystals](../screenshots/462-ruins-and-fire/temple2.png)

## Great temples

One stands round each lair of the keeper (`UnderworldLairs`), with its middle left empty. The ways that meet there run through it by gates, where nothing is built. The floor round its walls is level, so a walker can go from way to way without passing through. That floor is laid over whatever rock or lake was there.

![A great temple with square corners](../screenshots/462-ruins-and-fire/great0.png)
![A great temple with cut corners](../screenshots/462-ruins-and-fire/great1.png)
![Inside its corner](../screenshots/462-ruins-and-fire/great0-inside.png)

## Chests

The chest of a home or temple and the cache of a camp hold what a miner's cache of the same strength holds (`treasure.json:mineBands`), and the strength is that of the tile the chest stands on, not that of a mine. Each fills again as a [miner's cache](mines.md#chests) does.
