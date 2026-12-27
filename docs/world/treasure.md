# Treasure maps

Use a map, search the circle it shows, dig, beat the guards. Decided by [ADR-088](../adr/ADR-088-treasure-maps.md). Numbers live in `resources/config/treasure.json`, which the server never sends to clients.

## Flow

1. Use a map (hotbar, primary action) in the overworld. After a short study the world map and the minimap show a circle. Only then is the map used up.
2. Dig where you stand (the tracker card on the right). The dig takes `treasure.json:digSeconds`; moving, taking damage or dying cancels it. Dig is grey while you dig and while the guards stand, and a refused request is said.
3. The answer is far, near, very near, or the hit (`treasure.json:findRadiusTiles`).
4. A hit raises the guards. Kill them all and the treasure bursts onto the ground, claimed by the digger like monster loot. Campfires, walls and roofs do not keep them away, and where the ground around has no room they rise on the treasure itself; it is never paid unfought. While a trade, a duel or a held save locks the bag the win waits; a hunter who leaves then is paid as they leave, unless the server has stopped ticking: then nothing drops and the hunt stays.
5. **Give up** (two clicks, not a double click) ends the hunt. The map is not returned.

One hunt per character. A second map stays in the bag while one runs. The hunt survives logging out and server restarts; guards do not, and digging again raises new ones. Guards also leave when the digger dies or stays beyond `treasure.json:guardLeashTiles` for `treasure.json:guardAwaySeconds`.

Guards give no gold, items, experience, Power, bounty or codex progress.

## Server authority

- The tile never leaves the server. The client gets the circle's centre, offset once by a secret roll and stored with the hunt, so asking again shows the same circle. While the guards stand or a dig runs, a second map or a resumed session is told that instead.
- The place, the offset, the guards, the loot and the drops are rolled with the secret gameplay key (domain `Treasure`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)).
- The place is searched off the tick over pure terrain samples, so no chunk is loaded. It is dry land, outside villages and shrines, at least `SiteSearches.BuildingMarginTiles` from any player structure, and between `treasure.json:minDistanceTiles` and `treasure.json:maxDistanceTiles` from where the map was used. A walk must lead back to the player over dry or wadeable ground, one height level at a time.
- That walk reads generated terrain only: ground players changed afterwards does not count.
- The hunt's row is deleted before the treasure drops, so a restart between the last kill and the save cannot pay twice. A failed delete pays nothing and the hunt is still there after the restart.

## Maps and drops

The maps are tiers: `treasure.json:maps` gives each one its item, the lowest monster stage it is for, and its treasure.

| Source | Chance per event | Map tier |
| :--- | :--- | :--- |
| Elite, champion or mythic kill | `treasure.json:eliteMapChance` | stage of the monster |
| Boss kill | `treasure.json:bossMapChance` | stage of the monster |
| Crypt chest | `treasure.json:cryptChestMapChance` | stage of the ground |
| Fish caught | `treasure.json:fishingMapChance` | stage of the ground |

Kills far below the player's stage drop no map, by the same rule as other fallback loot. Maps can be traded; the merchant buys them. The wandering trader ([ADR-089](../adr/ADR-089-wandering-trader.md)) sometimes offers one old map, above its list price (`traders.json:profiles.priceMarkupPercent`).

A treasure holds gold, materials, sometimes an enchant scroll and sometimes the next tier's map. Its average is about what 30 minutes of hunting that tier earns, and each of hunting and fishing gives about one map in two hours. `TreasureTableTests` checks both from the shipped config and `docs/balance/`.

## Known gap

A move between worlds stores the hunts before the character. If the hunt store is failing at that moment, the world the player moved to still saves the character at its next flush, without the hunt. If the server stops before the hunt is stored, the used map is lost and no hunt is left.
