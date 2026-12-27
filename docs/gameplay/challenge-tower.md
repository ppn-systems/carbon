# Challenge tower

Thirty solo floors, entered from the Tower Keeper in Skyhaven. Decided by [ADR-095](../adr/ADR-095-challenge-tower.md). Numbers live in `resources/config/tower.json`, which the server never sends to clients.

## Flow

1. Talk to the Tower Keeper. The window shows the best floor cleared, the floors a run may start on and this week's milestone rewards.
2. Choose a start floor. The server reserves one of 16 arenas in the `tower` world and moves the player there. With every arena taken the request is refused; there is no queue.
3. Kill the whole wave within the floor time. Every fifth floor has a boss. Monster levels rise evenly from floor 1 to floor 30. Each band of five floors has its own boss: Slime King, Orc Warlord, Tidecaller Hydra, Mire Matriarch, Tempest Roc and Crypt Warden. Minions a boss calls have the boss's level, must die before the floor is cleared and give nothing.
4. After a rest the next floor starts. Health and mana are not refilled. After floor 30 the climber stays 4 seconds on the top and is then sent home; the floor, the quest and the achievement are recorded at the last kill, nothing can hurt the climber any more, and leaving also completes the run.
5. The run ends on clearing floor 30, on death, on the floor time running out, on leaving, or after being disconnected longer than the grace time. The player returns to Skyhaven alive with full health and loses nothing.

A run starts on floor 1, or on the floor after any passed milestone (6, 11, 16, 21, 26).

## Rewards

Each milestone (floors 5, 10, 15, 20, 25, 30) pays gold, enchant scrolls and ingots once a week. The week changes at 00:00 UTC on Monday. A milestone can be claimed at the Tower Keeper once its floor has ever been cleared. The claim is marked in the store before the reward is paid on the tick; a reward that cannot be paid takes the mark back. If the store commits the mark but its answer is lost, or the server stops between the mark and the character save, that week's reward is lost; it is never paid twice. The week of a stored claim only moves forward.

Tower monsters give no gold, items, Power or bounty and codex progress. The balance report compares a week of rewards with two hours of hunting, and each boss floor with its time limit ([balance/balance-report.md](../balance/balance-report.md)).

## Rules in the arena

- Arenas are separate: players in different arenas never see or hit each other.
- No building, harvesting, resting or dropping items, and no duels ([ADR-084](../adr/ADR-084-consensual-duels.md)).
- Only the Tower Keeper leads into the tower. A portal, waystone or home recall never does, and leaving by one ends the run.

## Server authority and storage

- Waves are rolled on the tick with the secret gameplay key (domain `Tower`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)). No packet names a wave before it spawns.
- The client sends `TowerCommand` and shows `TowerChangedEvent`.
- Stored per character (`tower_progress`): highest floor, week and claimed milestones. A run in progress is not stored, so a restart returns the player to Skyhaven.
- The Tower Keeper is placed by `SkyhavenPopulation` beside the Skyhaven plaza.
