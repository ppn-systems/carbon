# ADR-122: Way-finding: death loot on the death screen and party pings

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amends**: [ADR-031](ADR-031-player-death-state-respawn-and-gold-drop.md) D12, [ADR-038](ADR-038-retire-dead-wire-opcodes-and-fields.md) D7
- **Scope**: `contracts/`, `server/`, `desktop/`, `engine/Carbon.Maps`, `engine/Carbon.Progression`, `resources/`

## Context

The player is told what to do but not where. The server drops gold where a player dies and the client says nothing about it. A quest names a monster or a biome without a direction. A party member cannot point at a place. The owner delegated this decision.

## Decision

- **D1 — `PlayerDeath` carries the loot.** It gets `GoldDropped` (`long`) and `LootLifetimeSeconds` (`ushort`, `deathPenalty.lootLifetimeSeconds` of `economy.json`). This brings back one field ADR-038 D7 removed, now with a reader: the death screen says how much gold dropped and counts down. For 0 gold it says nothing. A duel drops no gold (ADR-084 D8).
- **D2 — The client tracks the loot after the respawn.** The navigation banner points at the death spot with the countdown until the player is within 3 tiles or the loot expires. In another world it names that world and shows no arrow. A pin the player tracked before comes back afterwards. Nothing of this is saved.
- **D3 — Quest marks are the client's own.** A quest in `quests.json` may list `guide` biomes, written by hand; `spawning.json` stays server-only. The client searches the public terrain generator for the nearest listed biome, off the frame: a spiral of 16-tile steps, at most 2000 tiles. A listed cavern marks the nearest cave entrance, whose position is derived from the public seed. Boss goals mark a biome, never a lair. No wire change.
- **D4 — Party ping.** C2S `PartyPing` (`0x500C`): `TileX` (`int`), `TileY` (`int`), `Kind` (`PartyPingKind`: go, danger, loot). S2C `PartyPingShown` (`0x5024`): `SenderName`, `TileX`, `TileY`, `Kind`. The server relays a ping to the members of the sender's party who are in the sender's world, the sender included, and not to one who blocked the sender. It drops a ping of a player with no party, of an unknown kind, beyond the tile bound, or beyond 3 in 5 seconds. A ping changes no world state, so it does not go through the tick.
- **D5 — The client shows a ping for 15 seconds**, one per sender, on both maps and as an arrow at the screen edge. Middle click on either map sends one, and so does a click in the world with the Ping key held (a rebindable action, Alt by default; bound to a mouse button, its press alone sends one, on the maps too): plain is go, with Shift danger, with Ctrl loot. Each kind has its own shape.

## Alternatives considered

- **The server computes quest marks.** It could point at real spawns and lairs, which is server-only information.
- **Pings through party chat.** A chat line cannot carry a tile without parsing text on the client.
- **Keeping the death loot tracking across a restart.** It would change the saved map for a marker that lives five minutes.

## Consequences

- Two new opcodes and two new fields. A client of an earlier build cannot read `PlayerDeath`; the handshake already refuses it.
- A quest mark is an estimate: the search skips river shaping while it scans and checks only the tiles it picks.

## Note (2026-12-25, prompt #235)

D1 also carries `ReviveDiamonds` (`int`), the price of reviving in place: like the loot, it is what the death screen needs to say, so it travels with the news of the death ([ADR-031](ADR-031-player-death-state-respawn-and-gold-drop.md), note of the same date).

