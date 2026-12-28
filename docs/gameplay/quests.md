# Quests

One chain of quests, in chapters, that leads a new player from the first night to the high levels and the top of the tower. Decided by [ADR-107](../adr/ADR-107-quest-chain.md) and [ADR-121](../adr/ADR-121-quest-chapters-6-to-10.md). The chain lives in `resources/config/quests.json`, which clients receive; the text is in the locale files under `quest.<id>.*`.

## Playing it

- The first quest is taken on entering the game. Every later one is taken and turned in from the quest book.
- The book opens with `GameAction.Quests` (rebindable), or by talking to the Elder in Skyhaven. It lists the finished quests and the current one by chapter; a finished quest can be read again.
- A letter shows what its quest asks for. When a quest is handed in, its letter stays for a moment, stamped as completed, before the next one takes its place; a skipped quest has no such moment.
- One line under the right-hand HUD column shows the goal and its count. The book turns it off and on.
- A talk quest is turned in beside its NPC. In Skyhaven, the minimap and the world map mark an NPC that stands at a fixed place; the Tower Keeper is not marked.
- Other goals that have a place are marked too; see [Where to go](#where-to-go).
- A quest that asks for a rift tier or a world boss has a **Skip** button in the book. It pays nothing. The chain has a solo quest right before each of them. A rift can be run alone; a world boss on a server needs other players. In a singleplayer world a horn calls one, weaker for one hero, and the quest says so ([world-boss.md](world-boss.md)).
- Creative mode takes, counts and pays nothing.

## Words

A thing is called what the game calls it: goals, texts, hints, notices and tips use the names of the item, monster, structure, biome and world lines, in both languages. Skyhaven is "Vân Thành" and the Overworld "Hạ Giới" in Vietnamese. A key is written as its `{key_…}` placeholder. `WordingTests` holds this.

## Where to go

The minimap, the World Map and an arrow at the screen edge, with the distance, point at the unfinished goal
([ADR-122](../adr/ADR-122-way-finding-death-loot-and-party-pings.md) D3). The mark is by the goal's kind:

| Goal | Mark |
| :--- | :--- |
| Reach a biome, or a quest with a `guide` list of biomes | The nearest area of one of them, drawn as a dashed circle: an area, not a point. |
| A goal only in the Cavern | The nearest cave entrance. |
| Any of the above, seen from Skyhaven | The portal to the Overworld. |
| Talk (in Skyhaven) | The NPC. |

The client searches the public terrain off the frame, out to `BiomeAreaSearch.MaxRadius`, and searches again only when the player has
moved `QuestGuide.SearchAgainTiles` or arrives in the area with the goal unfinished. It may give nothing when no listed biome is that
close. A boss goal marks a biome, never a lair.

`guide` is written by hand in `quests.json` for Kill and Boss quests. `spawning.json` stays on the server, and a
server test checks that each listed biome spawns the monster or holds its lair.

## What counts

| Goal | Counts |
| :--- | :--- |
| Kill, Boss | Each kill the player is credited with. |
| Craft | Each item a craft produces. |
| Gather | The number of that item in the bag. What is already carried counts. |
| Build | A structure of that kind the player finishes; one they already own nearby counts at once, and building another always counts. |
| Reach | Stepping into the biome; a biome already in the Codex counts at once. |
| Realm | The character's level. A level already reached counts at once. |
| Sleep, Fish, Enhance | Resting at a bed, a landed catch, a successful enhancement. |
| TowerFloor, RiftTier | The floor or tier cleared. The best one already stored counts at once. |
| WorldBoss | Earning a share of a world boss. |
| Socket | Setting a gem into a socket. |
| Harvest | Harvesting a crop from your own plot; a guest's harvest does not count. |
| Tame | A tamed beast. |
| Talk | Turning in beside the NPC. |

Apart from the finished states above, only what happens after a quest is taken counts. Progress never goes down. Inside a rift only the rift tier counts.

A build goal reads only the chunks the server has in memory, so a structure far away, or in another world, may have to be built again.

## Rewards

Gold (`CurrencyReason.Quest`), experience and items, paid once. With no room for the items, or for the gold in a full wallet, nothing is paid and the quest stays open; for the wallet, a notice names the gold that does not fit. Chapters 1 to 5 are worth about three hours of hunting at the levels of their chapters. Chapters 6 to 10 are worth about fifteen: about 10 minutes of hunting in gold (never more than 20) and 20 minutes in Power for each quest, plus consumables.

## Server

The client sends `AcceptQuest`, `TurnInQuest`, `TrackQuest` or `SkipQuest` and shows `QuestChangedEvent`. The quest state is saved in the character's row, so a reward and the step past its quest are written together. The row keeps the id of the current quest, and entering a world finds its place by that id: reordering the chain keeps each character on the same quest, and a character whose quest was removed starts the quest at the same count anew. A deed is reported where it succeeds, through `PlayerDeeds`, to `QuestGoals.OnPlayerDeedLocked`, which advances goals and pays nothing; `QuestHandIn` and `QuestReward` pay. Which deed counts for which goal, and whether a request fits, are the engine's `QuestGoalRules` and `QuestChainRules`, which the client asks too.

Editing `quests.json` needs a server restart ([server settings](../technical/server-settings.md)). The server refuses to start when a quest names a monster, item, structure, biome or NPC that does not exist.
