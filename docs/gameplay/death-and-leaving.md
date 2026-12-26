# Standing up and leaving

What happens to a character right after they stand up, and when their connection closes in the middle of a fight. The decisions are in [ADR-124](../adr/ADR-124-fair-fights.md); the revive protection is the length of the `protected` status in `resources/config/status_effects.json`, the war protection and the stay are in `FairFightRules` (`engine/Carbon.Combat`).

## Protection after standing up

- A revive paid with a Diamond protects for 5 seconds. Standing up in a [guild war](../social/guild-war.md), at its start and after being downed, protects for 4 seconds. A free respawn lands in the sanctuary and needs none.
- Monster attacks, shots from monsters and players, the status effects they apply, cavern traps, lightning and war blows do nothing, and monsters do not pick the player as a target. Drowning and what the player does to themselves still count.
- It ends at once when the player attacks, uses a skill, throws something or steps up to take a war flag. Drinking a potion or eating keeps it.
- The owner sees it as the buff **Protected**.

## Coming back after a lost connection

A client that loses its connection in a world shows that it is reconnecting until the hero is back, and signs in again by itself, always over a new handshake. A path that dies without closing is noticed in a world after 10 seconds without an answer; in the menu, at sign-in and while a world is entered after 20 seconds, since nothing there reconnects by itself.

## Quitting in a fight

A player who dealt or took damage in the last 6 seconds and then quits, or loses the connection, stays in the world for 10 seconds. The character cannot act but can be hit.

- A death in that time is a normal death: the gold drops and the character is saved dead. Dropped gold lies where the fallen could have stepped: a pile thrown into rock, behind a wall or below a cliff lies at the body instead.
- Signing the same character in again takes over the same body, with its health and bag as they are by then. Another character of the account has to wait until the 10 seconds are over.
- An open trade is cancelled at once, and the player cannot be asked to trade, duel or join a war.
- The character leaves at once, as before, in a duel, a guild war, the challenge tower or a rift, in creative or god mode, on a kick or a ban, on a move to another world and when the server stops.
