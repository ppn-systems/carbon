# Quests

One chain of 25 quests in five chapters that leads a new player from the first night to the first boss. Decided by [ADR-107](adr/ADR-107-quest-chain.md). The chain lives in `resources/config/quests.json`, which clients receive; the text is in the locale files under `quest.<id>.*`.

## Playing it

- The first quest is taken on entering the game. Every later one is taken and turned in from the quest book.
- The book opens with `L` (rebindable), or by talking to the Elder in Skyhaven.
- One line under the right-hand HUD column shows the goal and its count. The book turns it off and on.
- A talk quest is turned in beside its NPC. In Skyhaven, the minimap and the world map mark that NPC.
- Creative mode takes, counts and pays nothing.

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
| Talk | Turning in beside the NPC. |

Apart from the finished states above, only what happens after a quest is taken counts. Progress never goes down.

A build goal reads only the chunks the server has in memory, so a structure far away, or in another world, may have to be built again.

## Rewards

Gold (`CurrencyReason.Quest`), experience and items, paid once. With no room for the items nothing is paid and the quest stays open. The whole chain is worth about three hours of hunting at the levels of its chapters.

## Server

The client sends `QuestCommand` (accept, turn in, track) and shows `QuestStatus`. The quest state is saved in the character's row (migration `0043_character_quests`), so a reward and the step past its quest are written together. A deed is reported where it succeeds, through `OnPlayerDeedLocked` in `AuthoritativeWorld.Quests.cs`.

Editing `quests.json` needs a server restart. The server refuses to start when a quest names a monster, item, structure, biome or NPC that does not exist.
