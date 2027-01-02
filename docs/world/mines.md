# Mines

Cave entrances on the overworld lead down into caverns. Decided by [ADR-076](../adr/ADR-076-procedural-cave-entrances-and-underground-caverns.md) and [ADR-194](../adr/ADR-194-mines-worth-the-way-down.md). The kinds and their numbers are in `resources/config/mines.json`; chest loot is in `resources/config/treasure.json`, which the server never sends to clients.

## Where they are

`CaveEntranceResolver` cuts the world into square cells of `CaveEntranceResolver.CellSize` tiles and places at most one entrance in a cell, on dry flat land away from the origin and from villages. Every entrance has one pocket of caverns under it, and pockets never touch.

## Five kinds

The land above gives the kind. The entrance, the rock, the air and the props below show it at first sight.

| Kind | Lies under | Props of its own | Trap |
| :--- | :--- | :--- | :--- |
| Stone | plains, forests, blossom woods, savanna | bones, webs, stalagmites | spikes (bleeding), spore vent (poisoned) |
| Frost | tundra, alpine peaks | icicles, frozen bones | frost rime (slowed) |
| Sand | dune desert, mesa | buried pillars, sand drifts | sand blades (bleeding) |
| Bog | swamp, jungle | cave roots, glowing caps | spore vent (poisoned) |
| Ember | volcanic ashland | cracks with embers, basalt | ember vent (burning) |

Each kind also favours one ore of its tier's band and weighs up some of the cavern's monsters.

## Traps

A trap takes a share of the victim's full health that grows with the zone tier, and traps lie thicker with it. None lies near the ladder, and there is always a way past them to every chamber and chest. A warding potion shortens what a trap leaves behind.

## Chests

- **Crypt chest.** Guarded by the warden; its loot comes from the pool of the mine's strength. It fills again as [ADR-126](../adr/ADR-126-waystone-choice-crypt-refill-and-shrines.md) says.
- **Miner's cache.** One or two in ore alcoves away from the crypt, unguarded. A cache holds a few stacks and fills again once it has stood empty for the crypt's refill time and nobody is near.

## Great rocks

A great rock is a boulder two tiles wide that keeps a secret (ADR-228). All great rocks of a place look alike, in the colours of its mine. It lies among the ore where some of the plain boulders would have. It breaks with a pick of the tier its place asks, gives stone, and at that moment the server draws one thing more by the strength of the place (`treasure.json:greatRocks`): nothing, coal, ore, mana crystal, a rough gem, or a monster that comes out after a short pause. Where no monster can come, it gives the band's most common ore; in the strongest band silverthorn, gold and emberite tie at 16, and it gives gold. A monster called where the mine has unloaded or nobody is near does not come, and nothing falls instead. A broken one stays broken.

![A great rock on the floor of each kind of mine beside the hero and a boulder, whole, cracked and gone](../screenshots/465-rocks-that-keep-a-secret/great_rock.png)

![A great rock breaking in each kind of mine](../screenshots/465-rocks-that-keep-a-secret/great_rock_break.png)

## Walls that give way

About two mines in five have a side chamber behind a cracked wall (ADR-228), more of them where the land is stronger (`mines.json:bands.chamberChancePercent`). The wall fills a mouth one or two tiles wide, has a great crack, and a draught drives dust out of it that shows in the dark. No pick opens it: a hero who strikes it is told that it needs a blast. An iron or an ember charge set down by it brings it down, a small one does not, and it stays down. Creative Mode is not play: it clears a cracked wall as it clears everything, whatever its hardness.

Behind it lie two to four veins of the band's best ore. In about half the chambers one of them is a great rock instead, never more than one, and it stands farthest from the wall. Two free tiles lie between any two of them. Some chambers hold a miner's cache too (`chamberCacheChancePercent`). All of it is worth less than one miner's share of a motherlode of the band. No way to the ladder, a chest, a cache, the warden or a motherlode leads through such a wall, no monster comes out of the dark behind it, and neither the map nor the screen shows what is there until it is open. The chambers come from the world's seed, carved into solid rock after everything else is placed.

![A side chamber of each kind of mine, with its cracked wall standing and brought down](../screenshots/467-walls-that-give-way/cracked_wall.png)

## The motherlode

From the second band of ore on, about one mine in three holds a motherlode (`mines.json:motherlodeChancePercent`): a mass three tiles wide in the farthest ore alcove, of the ore its band names. Veins of that ore glow in the walls of the way there.

It breaks in four stages. Everyone whose blows did damage gets a share of their own at each stage (`treasure.json:motherlode:shareVeins` veins' worth), so helping costs nobody anything. When the second and third stage break, a rumble and falling dust tell of a pack that comes out of the dark half a second later (`spawning.json:motherlodePack`).

A spent mass grows back `treasure.json:motherlode:regrowHours` after its last stage, unseen, also over a restart. The map marks it once the hero has seen it and drops the mark when it is found spent.

## For operators

`mines.json` is built into the server and the client, so an edit needs a new build. A world stored by an older generator version is refused at start: **a new world is needed** for this change.
