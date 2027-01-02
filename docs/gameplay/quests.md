# Quests

One chain of quests, in chapters, that leads a new player from the first night to the high levels and the top of the tower. Decided by [ADR-107](../adr/ADR-107-quest-chain.md) [ADR-121](../adr/ADR-121-quest-chapters-6-to-10.md) and [ADR-223](../adr/ADR-223-a-story-with-a-reason.md). The chain lives in `resources/config/quests.json`, which clients receive; the text is in the locale files under `quest.<id>.*`.

## Playing it

- The first quest is taken on entering the game. Every later one is taken and turned in from the quest book.
- The book opens with `GameAction.Quests` (rebindable), or by talking to the Elder in Skyhaven. It lists the finished quests and the current one by chapter; a finished quest can be read again.
- A letter shows what its quest asks for, who tells it and the level it is meant for; the words change as the quest goes from offered to open to ready to hand in. When a quest is handed in, its letter stays for a moment, stamped as completed, before the next one takes its place; a skipped quest has no such moment.
- One line under the right-hand HUD column shows the goal and its count. The book turns it off and on.
- A talk quest is turned in beside its NPC. In Skyhaven, the minimap and the world map mark an NPC that stands at a fixed place; the Tower Keeper is not marked.
- Other goals that have a place are marked too; see [Where to go](#where-to-go).
- A quest that asks for a rift tier or a world boss has a **Skip** button in the book. It pays nothing. The chain has a solo quest right before each of them. A rift can be run alone; a world boss on a server needs other players. In a singleplayer world a horn calls one, weaker for one hero, and the quest says so ([world-boss.md](world-boss.md)).
- Creative mode takes, counts and pays nothing.

## The story's data

Each quest in `quests.json` names its `speaker` (an NPC code, checked at server start), its `recommendedLevel` (1 or more, never lower than the quest before it; it stops nobody) and, where it has them, a `scene` (a lower_snake id) and a `choice`.

A `choice` is one of `first_ember`, `confession`, `embers` and `root_fire`, each with the options 1 and 2 and each asked by one quest. A quest with a choice can never be skipped. Its hand-in carries the answer: the server refuses a missing or unknown one, and one sent where none is asked, and then pays nothing and moves nothing. The answer is saved in the character's row together with the reward, never changes, and is told to that player alone. The reward is the same whatever the answer. The answer to `root_fire` also earns one of two titles ([achievements](achievements.md)).

## The story in the book

A letter has parts, as locale keys under `quest.<id>.`:

| Key | Read |
| :--- | :--- |
| `text` | When the quest is offered, and where a later part is missing. |
| `waiting` | While the goal is open. Optional. |
| `done` | When it can be handed in, and when a finished quest is read. Optional. |
| `hint` | Keys and places, set apart from the words, until the goal can be handed in. Optional. |

A scene is the pages `scene.<id>.<n>.text` with `scene.<id>.<n>.speaker` (an NPC code), from 1 until a number has no words.

- `awakening` opens the story when the character has finished nothing and opens the book for the first time in a visit.
- A quest's `scene` plays when its met goal is handed in, before anything is sent. After the last page, or when passed over, comes the question of the quest's choice, if it has one, and then the hand-in. Ended early by moving, a hit or closing the window, it sends nothing and plays again at the next hand-in.
- `ending` is one letter: its pages are read as paragraphs. It opens by itself only after the last hand-in, once the stamped letter has had its moment; later visits open the book as usual, and the last quest of the chain offers to read it again.
- A finished quest's scene can be read again from its letter.

Which scenes were seen follows from the count of finished quests; nothing else is saved.

The question of a choice is `quest.choice.<choice>.ask`, with the options `quest.choice.<choice>.1` and `.2` and what each leads to under `.1.leads` and `.2.leads`. A pick is asked once more before it is sent, and closing chooses nothing. A finished quest with a choice says what was answered.

Any of these keys may have a form for an answer already given, by the suffix `.<choice>_1` or `.<choice>_2`. `QuestText` takes the form that fits the character's answers, the latest choice first, and the plain key otherwise. A page may exist only in the two forms of one choice, where that answer is always given by then.

### Pictures

The words of the scene and the choice in these pictures are the screenshot tool's own, not the shipped story's.

| State | 960×540, English | 960×540, Vietnamese | 1920×1080, English | 1920×1080, Vietnamese |
| :--- | :--- | :--- | :--- | :--- |
| Letter | ![letter, small window, en](../screenshots/447-a-window-that-tells/letter-small-en.png) | ![letter, small window, vi](../screenshots/447-a-window-that-tells/letter-small-vi.png) | ![letter, usual window, en](../screenshots/447-a-window-that-tells/letter-usual-en.png) | ![letter, usual window, vi](../screenshots/447-a-window-that-tells/letter-usual-vi.png) |
| Scene | ![scene, small window, en](../screenshots/447-a-window-that-tells/scene-small-en.png) | ![scene, small window, vi](../screenshots/447-a-window-that-tells/scene-small-vi.png) | ![scene, usual window, en](../screenshots/447-a-window-that-tells/scene-usual-en.png) | ![scene, usual window, vi](../screenshots/447-a-window-that-tells/scene-usual-vi.png) |
| Choice | ![choice, small window, en](../screenshots/447-a-window-that-tells/choice-small-en.png) | ![choice, small window, vi](../screenshots/447-a-window-that-tells/choice-small-vi.png) | ![choice, usual window, en](../screenshots/447-a-window-that-tells/choice-usual-en.png) | ![choice, usual window, vi](../screenshots/447-a-window-that-tells/choice-usual-vi.png) |

## Words

The story is told only in the locale files. `quests.json` names which quest plays which scene and which asks which choice; the scene `awakening` opens the story and no quest names it.

| Key | Holds |
| :--- | :--- |
| `quest.<id>.text` | What is said when the quest is offered. |
| `quest.<id>.done` | What is said when the met goal is handed in. |
| `quest.<id>.hint` | Keys and places, apart from what anyone says. |
| `scene.<id>.<n>.text`, `scene.<id>.<n>.speaker` | One page of a scene, numbered from 1, and the NPC code of who says it. |
| `quest.choice.<id>.ask`, `quest.choice.<id>.<1\|2>`, `quest.choice.<id>.<1\|2>.leads` | The question, each option and what it leads to. |

A line may have a form for an answer already given, by the suffix `.<choice>_<1|2>`, in both forms and both languages. A line of the story holds at most three sentences, and `QuestStoryWordingTests` holds these rules.

A thing is called what the game calls it: goals, texts, hints, notices and tips use the names of the item, monster, structure, biome and world lines, in both languages. Skyhaven is "Vân Thành" and the Overworld "Hạ Giới" in Vietnamese. A key is written as its `{key_…}` placeholder. `WordingTests` holds this.

## Where to go

The minimap, the World Map and an arrow at the screen edge, with the distance, point at the unfinished goal
([ADR-122](../adr/ADR-122-way-finding-death-loot-and-party-pings.md) D3). The mark is by the goal's kind:

| Goal | Mark |
| :--- | :--- |
| Reach a biome, or a quest with a `guide` list of biomes | The nearest area of one of them, drawn as a dashed circle: an area, not a point. |
| A goal only in the Cavern | The nearest cave entrance. |
| Bounty | The nearest village, which has a Bounty Board. |
| Any of the above, seen from Skyhaven | The portal to the Overworld. |
| Talk (in Skyhaven) | The NPC. |

The client searches the public terrain off the frame, out to `BiomeAreaSearch.MaxRadius`, and searches again only when the player has
moved `QuestGuide.SearchAgainTiles` or arrives in the area with the goal unfinished. It may give nothing when no listed biome is that
close. A boss goal marks a biome, never a lair. An outpost, a treasure and a sea chest are not marked.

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
| Sleep | Lying down in a bed. With the target `inn`, only a bed of a wayfarer inn. |
| Fish, Enhance | A landed catch, a successful enhancement. |
| TowerFloor, RiftTier | The floor or tier cleared. The best one already stored counts at once. |
| WorldBoss | Earning a share of a world boss. |
| Socket | Setting a gem into a socket. |
| Harvest | Harvesting a crop from your own plot; a guest's harvest does not count. |
| Tame | A tamed beast. |
| Talk | Turning in beside the NPC. |
| Outpost | An outpost falls, for each fighter told of its fall. |
| Treasure | A treasure hunt won, as its achievement counts it. |
| Bounty | A bounty contract paid, as its achievement counts it. |
| SeaChest | Opening a sea chest that was filled by the fall of its guards. The same filling counts once for a player. |

Apart from the finished states above, only what happens after a quest is taken counts. Progress never goes down. Inside a rift only the rift tier counts.

Which fillings a player has already counted is held in the server's memory, so a restart forgets them.

A build goal reads only the chunks the server has in memory, so a structure far away, or in another world, may have to be built again.

## Rewards

Gold (`CurrencyReason.Quest`), experience and items, paid once. With no room for the items, or for the gold in a full wallet, nothing is paid and the quest stays open; for the wallet, a notice names the gold that does not fit. Chapters 1 to 5 are worth about three hours of hunting at the levels of their chapters. Chapters 6 to 10 are worth about fifteen, shared among each chapter's quests, plus consumables.

## Server

The client sends `AcceptQuest`, `TurnInQuest`, `TrackQuest` or `SkipQuest` and shows `QuestChangedEvent`. The quest state, with the answers to the choices, is saved in the character's row, so a reward and the step past its quest are written together. The row keeps the id of the current quest, and entering a world finds its place by that id: reordering the chain keeps each character on the same quest, and a character whose quest was removed starts the quest at the same count anew. A deed is reported where it succeeds, through `PlayerDeeds`, to `QuestGoals.OnPlayerDeedLocked`, which advances goals and pays nothing; `QuestHandIn` and `QuestReward` pay. Which deed counts for which goal, and whether a request fits, are the engine's `QuestGoalRules` and `QuestChainRules`, which the client asks too.

Editing `quests.json` needs a server restart ([server settings](../technical/server-settings.md)). The server refuses to start when a quest names a monster, item, structure, biome or NPC that does not exist.
