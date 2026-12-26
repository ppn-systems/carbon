# Treasure maps

Use a map, search the circle it shows, dig, beat the guards. Decided by [ADR-088](../adr/ADR-088-treasure-maps.md). Numbers live in `resources/config/treasure.json`, which the server never sends to clients.

## Flow

1. Use a map (hotbar, primary action) in the overworld. After a short study the world map and the minimap show a circle. Only then is the map used up.
2. Dig where you stand (the tracker card on the right). The dig takes `digSeconds`; moving, taking damage or dying cancels it. Dig is grey while you dig and while the guards stand, and a refused request is said.
3. The answer is far, near, very near, or the hit (`findRadiusTiles`).
4. A hit raises the guards. Kill them all and the treasure bursts onto the ground, claimed by the digger like monster loot. Campfires, walls and roofs do not keep them away, and where the ground around has no room they rise on the treasure itself; it is never paid unfought. While a trade, a duel or a held save locks the bag the win waits; a hunter who leaves then is paid as they leave, unless the server has stopped ticking: then nothing drops and the hunt stays.
5. **Give up** (two clicks, not a double click) ends the hunt. The map is not returned.

One hunt per character. A second map stays in the bag while one runs. The hunt survives logging out and server restarts; guards do not, and digging again raises new ones. Guards also leave when the digger dies or stays beyond `guardLeashTiles` for `guardAwaySeconds`.

Guards give no gold, items, experience, Power, bounty or codex progress.

## Server authority

- The tile never leaves the server. The client gets the circle's centre, offset once by a secret roll and stored with the hunt, so asking again shows the same circle. While the guards stand or a dig runs, a second map or a resumed session is told that instead.
- The place, the offset, the guards, the loot and the drops are rolled with the secret gameplay key (domain `Treasure`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)).
- The place is searched off the tick over pure terrain samples, so no chunk is loaded. It is dry land, outside villages and shrines, at least 8 tiles from any player structure, and between `minDistanceTiles` and `maxDistanceTiles` from where the map was used. A walk must lead back to the player over dry or wadeable ground, one height level at a time.
- That walk reads generated terrain only: ground players changed afterwards does not count.
- The hunt's row is deleted before the treasure drops, so a restart between the last kill and the save cannot pay twice. A failed delete pays nothing and the hunt is still there after the restart.

## Maps and drops

| Map | Monster stages | Item id |
| :--- | :--- | :--- |
| Old | 1–19 | 385 |
| Silver | 20–54 | 386 |
| Ancient | 55 and up | 387 |

| Source | Chance per event | Map tier |
| :--- | :--- | :--- |
| Elite, champion or mythic kill | `eliteMapChance` | stage of the monster |
| Boss kill | `bossMapChance` | stage of the monster |
| Crypt chest | `cryptChestMapChance` | stage of the ground |
| Fish caught | `fishingMapChance` | stage of the ground |

Kills far below the player's stage drop no map, by the same rule as other fallback loot. Maps can be traded; the merchant buys them. The wandering trader ([ADR-089](../adr/ADR-089-wandering-trader.md)) sometimes offers one old map, at 2–3 times its list price.

A treasure holds gold, materials, sometimes an enchant scroll and sometimes the next tier's map. Its average is about what 30 minutes of hunting that tier earns, and each of hunting and fishing gives about one map in two hours. `TreasureTableTests` checks both from the shipped config and `docs/balance/`.

## Known gap

The save made when a player moves between worlds writes the character directly and does not wait for an unsaved hunt. If the hunt store is failing at that moment and the server stops before the next flush, the used map is lost and no hunt is left.
