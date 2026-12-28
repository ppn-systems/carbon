# Outposts

Places of the open land held by monsters. Beat the leader, bring the banner down, and the land is won back
([ADR-205](../adr/ADR-205-land-one-wins-back.md)).

## Kinds and places

| Kind | Held by | Stands on |
| :--- | :--- | :--- |
| Gnoll camp: stakes, tents, stores, fire | gnolls | plains, forest, savanna, blossom woods |
| Broken watchtower: broken stone walls and pillars | the dead | tundra, peaks, mesa, desert |
| Ashen altar: standing stones round a slab, torches | a cult | swamp, jungle, ashland |

Each kind has three shapes, and `OutpostLayouts` draws every site's own from its tile, so no two are alike. The client
paints the ground under it from the same site. `OutpostBiomes` holds the table. `OutpostResolver` places them from the public
seed: its constants give the spacing and the distances kept from the first spawn, villages, shrines, balloons and cave
mouths. An operator finds the nearest one with `/locate`, by the name of its `OutpostKind`.

## The fight

- The garrison and its champion leader stand there when a player comes near, and leave unseen when everybody is far.
  They do not follow far from their posts, and count for no wandering budget. No wandering monster appears inside.
- They pay like any monster of their rank. Their stage is that of the ground.
- A garrison with losses is whole again after a while, never in view of a player.
- The war banner cannot be harmed while the leader lives. After the leader's death any player's blows bring it down.

## Freed

With the banner the place falls: the remaining guards are gone and everyone near is told. The fall is kept for good,
through unloading and restarts, for everybody on the server.

## Settings

`outposts.json` (server-only) holds the distances, the refill time, the number of guards and the species of each kind.
