# Base defence

A player can ask for an attack on their own base and win a reward for holding it ([ADR-096](../adr/ADR-096-base-defence-waves.md)). Nothing attacks a base that nobody asked to be attacked.

## Starting a battle

1. Build a **Guard Post** (structure `guard_post`) at home.
2. Craft a **War Horn** (item `war_horn`) at the forge.
3. Stand within `structures.json:defence.hornReachTiles` of the post and use the horn.

The horn is spent only when the battle starts. A refusal keeps it and says why:

| Refusal | Cause |
| :--- | :--- |
| No post | No standing guard post within reach |
| No rights | The caller does not own the post (guests may defend, not start), or it belongs to a faction |
| Bag locked | The caller is in a trade or a duel, or a guild vault save holds their bag |
| Horn owed | The post's tile still owes a war horn from a cancelled battle |
| Forbidden | Not the overworld, or near a village (Skyhaven and caverns are other worlds) |
| Cooldown | An overlapping plot of the owner or a linked owner fought less than `structures.json:defence.cooldownSeconds` ago |
| Busy | A battle already runs on an overlapping plot of the owner or a linked owner |
| World full | `structures.json:defence.maxBattles` battles already run in the world |

Two owners are **linked** when each has made the other a building guest. The cooldown belongs to the owner and covers every overlapping post of theirs or of a linked owner, so a second post does not reset it; another player's plot never blocks. It counts the time the world is running.

## The battle

- Monsters come in waves (`structures.json:defence.waveSizes`); the last one includes an elite. The next wave starts when the monsters are gone or after `structures.json:defence.waveSeconds`.
- Monsters appear between `structures.json:defence.spawnMinTiles` and `structures.json:defence.spawnMaxTiles` from the post and walk to it. They do not turn back to where they appeared.
- Their level matches the strongest entitled player near the post at the start.
- They break walls, doors and other solid pieces of the plot in their way, and the post. They never break chests, or anything that is not part of the plot.
- They drop nothing and count for no bounty or experience, whether a player or a spike trap kills them.

**The plot** is the structures within `structures.json:defence.plotRadiusTiles` of the post that belong to the post's owner or a linked owner. Making somebody a guest, or being made one, never puts a house under attack by itself.

**Won:** the post stands when the last wave is over (cleared, or out of time). **Lost:** the post falls, or no entitled player stays within `structures.json:defence.presenceRadiusTiles` for `structures.json:defence.presenceGraceSeconds`.

The top of the screen shows the wave, the monsters left, the post's durability and the time to the next wave.

## After the battle

- Every structure of the plot broken during the battle is rebuilt at `structures.json:defence.restoreDurabilityFraction` durability, with its owner, rotation, the floor below and its content. A furnace keeps what was in it. Spike traps and the guard post are not rebuilt. A farm plot comes back with its crop ([farming](farming.md)).
- Breaking a plot structure during the battle drops no material.
- The tiles of broken structures are **locked** until the battle ends: nothing can be placed, removed, repaired or built there. This is why a rebuilt structure never collides with something put in its place.
- A won battle bursts a reward out of the post: gold, building and smithing materials, and a chance of a rough gem, worth hunting time at that level (`DefenceRewardModel.HuntingHours`; see the [balance report](../balance/balance-report.md)). It is claimed by the player who blew the horn, or by a present defender. The table is `defence_reward` in `loot.json`, which the client never receives.

## Restarts

A server restart cancels a running battle. Broken structures are rebuilt when the world loads, the horn is returned to the player who blew it once they are online with a free bag slot and no trade, duel or vault save holding the bag, and no cooldown starts. Broken structures, the owed horn and the cooldown are saved with the chunk changes (`ChunkDelta`), so a world save in the middle of a battle does not keep the damage.

## Tuning

The `defence` object of `resources/config/structures.json`.
