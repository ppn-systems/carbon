# World boss

Every `world_boss.json:periodSeconds` one ground boss appears in the Overworld for everyone to fight ([ADR-102](../adr/ADR-102-scheduled-world-boss.md)). In a singleplayer world a horn also calls one ([ADR-201](../adr/ADR-201-a-horn-for-the-world-boss.md)). All numbers and the species list are in [`resources/config/world_boss.json`](../../resources/config/world_boss.json), which only the server reads.

## A turn

| Step | What happens |
| :--- | :--- |
| Announcement | `world_boss.json:announceSeconds` ahead, every world is told the boss and its map position. The species and the spot are chosen with a secret key, so nobody can work them out earlier. The species differs from the turn before. The turn and an unpaid share keep it by its monster id, so a reloaded list changes neither; a species no longer listed still comes and goes, and pays without its material and signature piece. |
| The spot | Walkable ground with nothing solid within `WorldBossSpotSearch.OpenTiles`, in a ring around the Overworld spawn, clear of player structures and at least the leash plus the village margin from every village, so the boss cannot be led into one. When none is found the turn is skipped and logged. |
| The search | It starts `WorldBossSchedule.SearchLeadSeconds` before the announcement and takes one bounded step a tick, so it does not stall the world. The village sites of the ring are built when the world starts. |
| No building | From the announcement until the end nobody can place a structure within `world_boss.json:structureClearanceTiles` of the spot, so the boss cannot be walled in. The client says so. |
| Appearance | The level follows the median equivalent stage of the players in the Overworld, from `world_boss.json:minLevel` to `world_boss.json:maxLevel`. Health starts at `world_boss.json:healthMultiplier` times the lair boss and grows with each newcomer, keeping the share that is left, up to `world_boss.json:maxScaledPlayers`. |
| Fight | It never hits structures and is pulled back past its leash. It calls no minions and drops no ordinary loot. |
| Quests and achievements | The defeat is a monster kill of the boss's kind (and a boss kill for quests) for the characters who qualified: quests, achievements, the codex and a bounty contract that names it, counted when the share is paid. It drops no season token. |
| Damage over time | An effect that takes a share of maximum health counts from the health of the same boss in an ordinary lair at that level, and one pulse never exceeds the damage of the blow that applied it. Ordinary monsters are unchanged. A pulse adds to the character's damage but is no blow, and only a blow makes a player count toward the health growth. |
| End | It is defeated, or leaves after `world_boss.json:durationSeconds` with no reward for anyone. |

A server restart cancels a running fight; nothing about a turn is saved.

## The horn (singleplayer)

The Titan Horn (`titan_horn`) is made at a forge. Only a singleplayer world has the item and its recipe; a server has neither, and there the timetable is the only way.

| Step | What happens |
| :--- | :--- |
| Blowing it | In the Overworld, away from villages. It is used like any item from the bag. |
| The spot | Looked for as for a scheduled turn. When it is found, the boss is announced `world_boss.json:calledAnnounceSeconds` ahead. |
| The price | One horn, taken when the boss appears. Closing or pausing the world before then keeps it. A horn no longer held, a hero gone or a locked bag means no boss. |
| Refused, the horn kept | A boss is announced or there, or a result is still shown; a scheduled boss is due within `world_boss.json:callHoldBackSeconds`; the hero is elsewhere or in a village; no open ground is found. |
| From the announcement on | An ordinary turn: the same fight, time, shares, claims and quest credit. The species is not the one shown last. |
| The timetable | A scheduled turn a called boss is in the way of appears after it. |

## Alone

In a singleplayer world the boss's health starts at `world_boss.json:aloneHealthMultiplier` times the lair boss instead of `world_boss.json:healthMultiplier`; further fighters add as on a server. Damage is the same.

## Reward

A character qualifies by damage (a share of the boss's maximum health) or by landing enough blows while spending enough time near it. No party is needed. Each character is paid once per turn: gold, materials sometimes the boss's own material and, rarely, its [signature piece](economy.md#boss-signature-items), worth hunting time (`world_boss.json:rewardHuntingHours`) at the character's own stage (checked by the balance simulation). Power is no more than an ordinary lair boss gives. A full bag leaves the items at the character's feet, reserved for them.

A qualified player is paid within a few seconds in Skyhaven, the Overworld or the caverns, whichever they are in. In the tower, a rift or the war field, or while the bag is locked (a trade, a duel), the share waits until they are free. The claim time (`world_boss.json:offlineClaimSeconds`) counts only while the character is offline: a disconnected player is paid on return within them. Unpaid shares are lost on a server restart.

With no room in the wallet for the most the share can pay, the whole share waits in the same way, and a notice tells the player once. It is rolled when it is paid.

## On the client

The server pushes `WorldBossChangedEvent` (`0x6960`) once a second: phase, species, position, time left, the player's own contribution and the result. The client shows a card in the right-hand column, a marker on the minimap and on the world map, and chat lines for the announcement and the end.

| Announcement on the map | Fight | Result |
| :---: | :---: | :---: |
| ![The world map with the boss marked](../screenshots/gameplay/world-boss-map.png) | ![The boss fight with the status card](../screenshots/gameplay/world-boss-fight.png) | ![The defeated boss and the player's share](../screenshots/gameplay/world-boss-result.png) |

The captures come from the real client in Vietnamese against a local server with a temporary patch: the boss was raised on demand next to the character, made harmless, and struck by a scripted blow.
