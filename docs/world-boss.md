# Scheduled world boss

Every two hours one ground boss appears in the Overworld for everyone to fight ([ADR-102](adr/ADR-102-scheduled-world-boss.md)). All numbers and the species list are in [`resources/config/world_boss.json`](../resources/config/world_boss.json), which only the server reads.

## A turn

| Step | What happens |
| :--- | :--- |
| Announcement | Ten minutes ahead, every world is told the boss and its map position. The species and the spot are chosen with a secret key, so nobody can work them out earlier. The species differs from the turn before. |
| The spot | Dry open land in a ring around the Overworld spawn, clear of villages and of player structures. When none is found the turn is skipped and logged. |
| Appearance | The level follows the median equivalent stage of the players in the Overworld, within the configured bounds. Health starts at a multiple of the lair boss and grows with each newcomer, keeping the share that is left, up to a participant limit. |
| Fight | It never hits structures and is pulled back past its leash. It calls no minions and drops no ordinary loot. |
| End | It is defeated, or leaves after twenty minutes with no reward for anyone. |

A server restart cancels a running fight; nothing about a turn is saved.

## Reward

A character qualifies by damage (a share of the boss's maximum health) or by landing enough blows while spending enough time near it. No party is needed. Each character is paid once per turn: gold, materials and sometimes the boss's own material, worth about fifteen minutes of hunting at its level (checked by the balance simulation). Power is no more than an ordinary lair boss gives. A full bag leaves the items at the character's feet, reserved for them. A player who disconnected is paid on return within five minutes.

## On the client

The server pushes `WorldBossStatus` (`0x1137`) once a second: phase, species, position, time left, the player's own contribution and the result. The client shows a card in the right-hand column, a marker on the minimap and on the world map, and chat lines for the announcement and the end.

| Announcement on the map | Fight | Result |
| :---: | :---: | :---: |
| ![The world map with the boss marked](screenshots/world-boss/announce-map.png) | ![The boss fight with the status card](screenshots/world-boss/fight.png) | ![The defeated boss and the player's share](screenshots/world-boss/result.png) |

The captures come from the real client in Vietnamese against a local server with a temporary patch: the boss was raised on demand next to the character, made harmless, and struck by a scripted blow.
