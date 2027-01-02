# Challenge tower

Solo floors without a top, entered from the Tower Keeper in Skyhaven. Decided by [ADR-225](../adr/ADR-225-a-tower-without-a-top.md) and [ADR-230](../adr/ADR-230-a-bag-to-open.md). The first replaces the floor count, the levels and the weekly rewards of [ADR-095](../adr/ADR-095-challenge-tower.md). Numbers live in `resources/config/tower.json`, which the server never sends to clients.

## Floors

- The tower has no top. A floor's monsters have the floor's number plus `TowerRules.LevelOffset` as their level, so each floor is one level harder than the one before. The one limit is the number itself: floors are named up to 65,535 (`TowerRules.HighestNamedFloor`); past it a run repeats the last floor, which pays nothing again.
- The monster curves are followed up to `tower.json:topLevel`. Above it, health and damage grow by `tower.json:growth` for every floor.
- Every `TowerRules.ChestFloors` floors one band of species and its boss stand (`tower.json:bands`); after the last band the first comes round again.
- What changes with the height (number of monsters, gold, bags) is in `tower.json:heights`. No number of a higher height is lower than the one before.

## Flow

1. Talk to the Tower Keeper. The window draws the tower floor over floor and tells, for the chosen floor, the monsters' level beside the hero's own stage with a word for how hard it will be, the time, the floor's gold and the bags of that floor or of the next fifth floor, and five marks for the floors up to it. It opens on the highest floor a climb may start on.
2. Press climb. The server reserves a free arena (`TowerArenaLayout.ArenaCount`) in the `tower` world and moves the player there. With every arena taken the request is refused; there is no queue. A climb starts on floor 1, or on the floor right after any passed fifth floor (`TowerRules.CanStartAt`).
3. Kill the whole wave within the floor time (`tower.json:floorSeconds`). Minions a boss calls have the boss's level, must die before the floor is cleared and give nothing. The display shows the floor, the monsters left and the time with a bar that empties and turns red in the last seconds.
4. In the rest (`tower.json:breakSeconds`) the next floor can be started at once with `Go now`, or the bound interact key. Health and mana are not refilled.
5. The run ends on death, on the floor time running out, on leaving, or after being disconnected longer than `tower.json:reconnectSeconds`. The player returns to Skyhaven alive with full health and loses nothing.

## Rewards

- A floor pays once, the first time it is passed. There are no weekly rewards.
- Every floor passed for the first time pays gold. A fifth floor also pays more gold and one tower bag of that height, I to VI. A tenth floor pays a gem bag besides.
- The pay is handed over at once. What the bag or the purse cannot hold waits at the Tower Keeper, where one button takes all of it. Storing the passed floor is what records the pay.
- A bag is an item: it can be kept, stacked, traded and sold. Held in the hand and used, it is gone and what was drawn for it takes its place.

### Opening a bag

- `resources/config/item_bags.json`, which the server never sends to clients, says for each bag how many things are drawn and from what, with their weights.
- A tower bag holds what the chest of its height held before: scrolls, ingots, lucky tickets, rough gems and gems. A gem bag holds one gem of a certain level for sure: I from floor 1, II from floor 31, III from floor 71. Gems of levels IV and V are rare extra draws of the bags from floors 131 and 211.
- The draw happens when the bag is opened, from the server's secret gameplay randomness, and the bag and its contents change hands in one step, so a bag gives once.
- Without free slots for the largest draw the bag stays closed, and the client says how many are needed.

Tower monsters give no gold, items, Power or bounty and codex progress. The balance report lists each fifth floor with its level, boss time and worth of pay ([balance/balance-report.md](../balance/balance-report.md)).

## Rules in the arena

- Arenas are separate: players in different arenas never see or hit each other.
- No building, harvesting, resting or dropping items, and no duels ([ADR-084](../adr/ADR-084-consensual-duels.md)).
- Only the Tower Keeper leads into the tower. A portal, waystone or home recall never does, and leaving by one ends the run.

## Server authority and storage

- Waves are rolled on the tick with the secret gameplay key (domain `Tower`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)). No packet names a wave before it spawns.
- The client sends `ViewTower`, `EnterTower`, `LeaveTower`, `StartNextTowerFloor` or `ClaimTowerReward` and shows `TowerChangedEvent`.
- Stored per character (`tower_progress`): the highest floor passed and the gold and items that wait. A run in progress is not stored, so a restart returns the player to Skyhaven.
- The Tower Keeper is placed by `SkyhavenPopulation` beside the Skyhaven plaza.

## How it looks

Smallest window.

| | English | Tiếng Việt |
| :--- | :--- | :--- |
| A new climber | ![a new climber, en](../screenshots/455-a-tower-without-a-top/tower_window_new-en.png) | ![a new climber, vi](../screenshots/455-a-tower-without-a-top/tower_window_new-vi.png) |
| Floor 30 passed | ![floor 30 passed, en](../screenshots/455-a-tower-without-a-top/tower_window-en.png) | ![floor 30 passed, vi](../screenshots/455-a-tower-without-a-top/tower_window-vi.png) |
| Floor 57 passed, things waiting | ![floor 57 passed, things waiting, en](../screenshots/455-a-tower-without-a-top/tower_window_high-en.png) | ![floor 57 passed, things waiting, vi](../screenshots/455-a-tower-without-a-top/tower_window_high-vi.png) |
| A boss floor not yet in reach | ![a boss floor not yet in reach, en](../screenshots/455-a-tower-without-a-top/tower_chosen-en.png) | ![a boss floor not yet in reach, vi](../screenshots/455-a-tower-without-a-top/tower_chosen-vi.png) |
| In the arena | ![in the arena, en](../screenshots/455-a-tower-without-a-top/tower_floor-en.png) | ![in the arena, vi](../screenshots/455-a-tower-without-a-top/tower_floor-vi.png) |
| A fight | ![a fight, en](../screenshots/455-a-tower-without-a-top/tower_fight-en.png) | ![a fight, vi](../screenshots/455-a-tower-without-a-top/tower_fight-vi.png) |
| The last seconds | ![the last seconds, en](../screenshots/455-a-tower-without-a-top/tower_last-en.png) | ![the last seconds, vi](../screenshots/455-a-tower-without-a-top/tower_last-vi.png) |
| A rest | ![a rest, en](../screenshots/455-a-tower-without-a-top/tower_rest-en.png) | ![a rest, vi](../screenshots/455-a-tower-without-a-top/tower_rest-vi.png) |
| A tenth floor passed | ![a tenth floor passed, en](../screenshots/455-a-tower-without-a-top/tower_chest-en.png) | ![a tenth floor passed, vi](../screenshots/455-a-tower-without-a-top/tower_chest-vi.png) |
| A bag with its card | ![a bag with its card, en](../screenshots/455-a-tower-without-a-top/bag_closed-en.png) | ![a bag with its card, vi](../screenshots/455-a-tower-without-a-top/bag_closed-vi.png) |
| The bag opened | ![the bag opened, en](../screenshots/455-a-tower-without-a-top/bag_opened-en.png) | ![the bag opened, vi](../screenshots/455-a-tower-without-a-top/bag_opened-vi.png) |

Wide window.

| | English | Tiếng Việt |
| :--- | :--- | :--- |
| Floor 30 passed | ![floor 30 passed, en, wide](../screenshots/455-a-tower-without-a-top/tower_window-en-wide.png) | ![floor 30 passed, vi, wide](../screenshots/455-a-tower-without-a-top/tower_window-vi-wide.png) |
| A boss floor not yet in reach | ![a boss floor not yet in reach, en, wide](../screenshots/455-a-tower-without-a-top/tower_chosen-en-wide.png) | ![a boss floor not yet in reach, vi, wide](../screenshots/455-a-tower-without-a-top/tower_chosen-vi-wide.png) |
| A tenth floor passed | ![a tenth floor passed, en, wide](../screenshots/455-a-tower-without-a-top/tower_chest-en-wide.png) | ![a tenth floor passed, vi, wide](../screenshots/455-a-tower-without-a-top/tower_chest-vi-wide.png) |
