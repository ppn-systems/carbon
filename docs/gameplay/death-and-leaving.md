# Standing up and leaving

What happens to a character right after they stand up, and when their connection closes in the middle of a fight. The decisions are in [ADR-124](../adr/ADR-124-fair-fights.md).

## Lava

The underworld's lava can be walked into (ADR-227 D8). It takes `LavaBurn.HealthShare` of full health every second, by time and not by steps, and sets one on fire; a ward lowers it, and whom nothing harms (`IsUnharmable`, creative and god mode) is not burned. Dying of it, or of the fire it left, is a death of its own. Creatures with `walksInLava` in `monsters.json` walk through it; all others keep out. Nothing is lost in it: a drop lies at its edge, and who logs in or revives over it stands ashore.

One is in it as in water (`LavaWading`): a figure sinks a little at the shore and to the waist further in, by the distance from the shore, and is slowed by the water's own speeds (`water.json`), down to that of swimming. A jump clears the surface. Creatures of the fire are not slowed.

The shore of a lake is drawn as a water shore is (`docs/art/look.md`, shores): a flowing line with rounded corners (`ShoreLine`), singed ground, a bank of the land's own things (`LavaShoreStyle`), a broken hot line and darker melt. Walking and the harm follow the tiles, so the picture differs from them by a few art pixels.

The lakes of the underworld, of lava and of water, are uneven: each has one or two lobes, some have an island, and neighbours may grow into one (`UnderworldLakes`).

![The four shores before (left) and after](../screenshots/471-lava-that-burns/shore_before_after.jpg)
![A lake of each land from far off](../screenshots/471-lava-that-burns/lakes.jpg)
![A small pool](../screenshots/471-lava-that-burns/pool.jpg)
![Lava in the Sea of Fire](../screenshots/471-lava-that-burns/firesea.jpg)
![A pool in the Glowcap Forest](../screenshots/471-lava-that-burns/glowcap.jpg)
![A pool on the Sunless Shore](../screenshots/471-lava-that-burns/sunless.jpg)
![A pool in the Crystal Forest](../screenshots/471-lava-that-burns/crystal.jpg)
![Lava moving over three seconds](../screenshots/471-lava-that-burns/motion.jpg)
![High, Reduce Motion and Low](../screenshots/471-lava-that-burns/quiet.jpg)
![A hero wading from one shore to the other, every fourth frame](../screenshots/471-lava-that-burns/wading.jpg)
![A hero in the middle of a lake](../screenshots/471-lava-that-burns/in_the_lake.jpg)

## Protection after standing up

- A revive paid with diamonds (`economy.json:deathPenalty.inPlaceReviveDiamonds`) protects for the length of the `protected` status (`status_effects.json:effects.durationSeconds`). Standing up in a [guild war](../social/guild-war.md), at its start and after being downed, protects for `FairFightRules.WarProtectionSeconds`. A free respawn lands in the sanctuary and needs none.
- Monster attacks, shots from monsters and players, the status effects they apply, cavern traps, lightning and war blows do nothing, and monsters do not pick the player as a target. Drowning and what the player does to themselves still count.
- It ends at once when the player attacks, uses a skill, throws something or steps up to take a war flag. Drinking a potion or eating keeps it.
- The owner sees it as the buff **Protected**.

## Coming back after a lost connection

A client that loses its connection in a world shows that it is reconnecting until the hero is back, and signs in again by itself, always over a new handshake. A path that dies without closing is noticed in a world after a silence of `TcpLink.WorldSilenceMilliseconds`; in the menu, at sign-in and while a world is entered it takes twice as long (`TcpLink.MissesElsewhere`), since nothing there reconnects by itself.

## Quitting in a fight

A player who is still in combat (`PlayerState.IsInCombat`, a short time after the last damage dealt or taken) and then quits, or loses the connection, stays in the world for `FairFightRules.LingerSeconds`. The character cannot act but can be hit.

- A death in that time is a normal death: the gold drops and the character is saved dead. Dropped gold lies where the fallen could have stepped: a pile thrown into rock, behind a wall or below a cliff lies at the body instead.
- Signing the same character in again takes over the same body, with its health and bag as they are by then. Another character of the account has to wait until that time is over.
- An open trade is cancelled at once, and the player cannot be asked to trade, duel or join a war.
- The character leaves at once in a duel, a guild war, the challenge tower or a rift, in creative or god mode, on a kick or a ban, on a move to another world and when the server stops.
