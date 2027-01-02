# Ruins below

What those left behind on the Night of the Cut Ropes built under the mines. Decided by [ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D12. The generator places them from the world seed (`UnderworldRuinSites`, `GreatTempleSites`); nothing is placed by hand.

## Where they are

A ruin lies beside a way, with the level floor round it reaching onto that way, so it is always walked to. No piece of it is built within 3 tiles of a way's middle line, although the floor of a way can reach farther than that. Homes, camps and small temples keep off lakes, pools of lava and the landings round the hubs; a great temple stands at its lair whatever is there. No vein, rock or other growth stands in a ruin or its yard.

A ruin is marked on the map once its ground has been seen, each kind with its own mark, and `/locate lefthome`, `minerscamp`, `roottemple` or `greattemple` answers the nearest one below. The codex has a page for a home, a camp and the temples, filled once one has been seen.

![The four marks on the World Map, placed close together by the screenshot tool](../screenshots/462-ruins-and-fire/map-marks.png)

Every kind has plans of its own, and each may be laid east for west by one bit of the world seed. Positions are mirrored, pictures never are. Each plan names the tile its floor runs towards and the opening the path leads from (`RuinPlan`). In the drawings, `G` is a hearth, `B` a bowl, `L` a shelter, `S` a column, `K` a kneeling figure, `H` a chest, `M` a miner's cache, `R` a carved stone, `C` crates, `c` a fire, `x` a thing left behind, and a plain grey square is rubble.

No plan stands a wall directly south of a tall piece (hearth, column, bowl, figure, shelter), or a chest, stone, cache or fire in the two tiles north of one, where it would be hidden. The gate pillars of a great temple stand where the ways put them.

## Homes

Walls bend round a cold hearth in the back wall, with a chest, a thing or two left behind and a carved stone with a few words that shows them to whoever stands near. The long room has lost its east end, the round house its south-west, and the third is a house of two wings.

| In the game | Plan |
| :--- | :--- |
| ![The long room](../screenshots/482-plans-the-vanished-drew/home0.png) | ![The plan: the long room](../screenshots/482-plans-the-vanished-drew/home0-plan.png) |
| ![The round house](../screenshots/482-plans-the-vanished-drew/home1.png) | ![The plan: the round house](../screenshots/482-plans-the-vanished-drew/home1-plan.png) |
| ![Two wings](../screenshots/482-plans-the-vanished-drew/home2.png) | ![The plan: two wings](../screenshots/482-plans-the-vanished-drew/home2-plan.png) |

## Miners' camps

A hide on poles, a fire to rest and cook at, crates, a miner's cache and a carved stone. One camp lies in the open, one against the corner of a broken wall, one strung out aslant.

| In the game | Plan |
| :--- | :--- |
| ![A camp in the open](../screenshots/482-plans-the-vanished-drew/camp0.png) | ![The plan: a camp in the open](../screenshots/482-plans-the-vanished-drew/camp0-plan.png) |
| ![A camp against a wall](../screenshots/482-plans-the-vanished-drew/camp1.png) | ![The plan: a camp against a wall](../screenshots/482-plans-the-vanished-drew/camp1-plan.png) |
| ![A camp strung out](../screenshots/482-plans-the-vanished-drew/camp2.png) | ![The plan: a camp strung out](../screenshots/482-plans-the-vanished-drew/camp2-plan.png) |

## Temples of the Root Fire

The bowl of the fire, columns, a chest and a carved stone: a nave, an apse before an open court, and a cell before rows of columns.

| In the game | Plan |
| :--- | :--- |
| ![A nave](../screenshots/482-plans-the-vanished-drew/temple0.png) | ![The plan: a nave](../screenshots/482-plans-the-vanished-drew/temple0-plan.png) |
| ![An apse and its court](../screenshots/482-plans-the-vanished-drew/temple1.png) | ![The plan: an apse and its court](../screenshots/482-plans-the-vanished-drew/temple1-plan.png) |
| ![A cell before columns](../screenshots/482-plans-the-vanished-drew/temple2.png) | ![The plan: a cell before columns](../screenshots/482-plans-the-vanished-drew/temple2-plan.png) |

## Great temples

One stands round each lair of the keeper (`UnderworldLairs`). A square with a colonnade, or an octagon. The bowl is not there: the keeper stands in its place. Nothing stands within 6 tiles of the middle, and nothing but the ring itself on the two lines through it, so the keeper sees and walks there. Four figures kneel at the corners of the court. Four chests and four carved stones are drawn and two of each are kept at most, so that some are left whichever way the ways run.

The ways run through the ring by gates. Where a way crosses it, the wall is left out and a pillar stands on the wall tile at each side; two ways that cross close together share one gate. The floor round the walls is level, so a walker can go from way to way without passing through. That floor is laid over whatever rock or lake was there.

| Seen whole | In the game | Plan |
| :--- | :--- | :--- |
| ![The square temple from far above](../screenshots/482-plans-the-vanished-drew/great0-top.png) | ![The square temple](../screenshots/482-plans-the-vanished-drew/great0.png) | ![The plan: the square temple](../screenshots/482-plans-the-vanished-drew/great0-plan.png) |
| ![The octagon from far above](../screenshots/482-plans-the-vanished-drew/great1-top.png) | ![The octagon](../screenshots/482-plans-the-vanished-drew/great1.png) | ![The plan: the octagon](../screenshots/482-plans-the-vanished-drew/great1-plan.png) |

## Chests

The chest of a home or temple and the cache of a camp hold what a miner's cache of the same strength holds (`treasure.json:mineBands`), and the strength is that of the tile the chest stands on, not that of a mine. Each fills again as a [miner's cache](mines.md#chests) does.
