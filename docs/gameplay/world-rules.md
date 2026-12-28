# World rules

A singleplayer world has rules of its own: a difficulty, three rates and a festival. A server has none, and runs the game as it is. The decisions are in [ADR-202](../adr/ADR-202-rules-of-ones-own-world.md).

## Setting them

The form of a world has the row **World Rules**, which opens a page with one choice per rule and a sentence of what the chosen value does. The rules can be changed later from **Edit**; a change holds from the next time the world is opened. The list of worlds shows what differs from the game as it is.

## Difficulty

**Standard** is the game as it is. The others change it (`DifficultyNumbers` holds the factors):

| | Relaxed | Harsh |
| :--- | :--- | :--- |
| Gold lost at death | none | 1.5 times |
| Hunger | half as fast | as usual |
| Food keeps | twice as long, never longer than a food may keep | as usual |
| Monsters' damage | 0.7 times | 1.35 times |
| Monsters' health | as usual | 1.3 times |
| Monsters at night | as usual | 1.3 times as many |
| Chance of rare and better drops | as usual | 1.25 times |

A kill in a harsh world pays the SM and TN it pays in a standard one: the pay follows the health the monster would have there. Rare drops are raised among what a monster of that level can drop, at most to every drop. Drop chances stay on the server.

## One life

**One Life** is a fourth difficulty with the numbers of Harsh. It is chosen when the world is made and never changes, neither to it nor from it. Cheats and creative mode are off and stay off.

- **What ends a life**: what costs gold at death in any world. A fall in the rift, in the tower or in a duel is not a death and ends nothing.
- **No way back**: no return to the spawn point and no revival, diamonds included. The end is stored as it happens; quitting or killing the game does not undo it. Only a backup you made yourself does.
- **Looking on**: the death screen offers to look on or to leave. Who looks on flies through the world and sees it, is seen by nothing and touches nothing: no chest, no fight, no gathering, no trade. Monsters, hunger, weather, quests, the pause and sleep do not count them. Chat still works.
- **The list of worlds** shows such a world as ended, with the day and the power realm reached. It can still be opened.

The end belongs to the character. In a world opened to friends, a guest who dies looks on while the others play; the list shows the world as ended when the owner's character has died.

## Rates

- **SM and TN** ×1, ×2 or ×5: kills, quests and feats. What a command grants and what is refunded is not multiplied.
- **Growth** ×1, ×2 or ×4: crops, trees and bushes. A crop takes whole minutes, one at least.
- **Skill training** ×1, ×2 or ×5: the time of a training; the price of skipping follows the time left.

A window shows the time and the pay the world really uses.

## Festival

**Calendar** follows the dates. One [festival](../social/seasons.md) can be held all year, or none. It holds from the start of the world and needs no cheats; `/season` still changes it while the world runs.

## Operators and tools

The launcher keeps the rules in the world's `world.ini` (keys of `WorldRulesCodec`) and hands them to the host as `CARBON_SINGLEPLAYER_<KEY>` ([server settings](../technical/server-settings.md)). A word that is not on its list refuses the start; a `world.ini` with such a word leaves the world out of the list, with a line in the client's log. The host changes the config documents once, after the mods' overlays and at every reload, before they are read and sent. The balance tools judge the standard rules only.
