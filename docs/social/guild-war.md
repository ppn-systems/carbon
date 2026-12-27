# Guild war

Two guilds fight a scheduled battle for renown, and nobody loses anything they own. The decision is [ADR-097](../adr/ADR-097-guild-war.md); the numbers are constants in `engine/Carbon.Combat/War/GuildWarRules.cs`, and the battlefield is `engine/Carbon.Maps/War/WarfieldLayout.cs`.

## Flow

1. **Challenge**: a leader or officer types `/war <TAG>`. The other guild needs somebody online. Its leader and officers answer within five minutes, from the chat line, the war panel or the Social Hub's Invites tab. A member who presses the panel's buttons is told that only officers can answer. Until it is answered, a leader or officer of the challenging guild can withdraw it from the war panel. After a challenge is declined, withdrawn or left to run out, the same two guilds cannot challenge each other, either way, for ten minutes; a server restart forgets this.
2. **Sign-up**: five minutes. Members of both guilds sign up from the chat line or the war panel; not while in creative or god mode. A member must have been in the guild for 24 hours.
3. **Deploy**: three to ten a side, and the bigger side at most one more than the other. Sign-ups who cannot be taken at that moment are passed over and the next on the list takes the place; whoever is left out, for either reason, is told once. Fighters are taken to the `warfield` world. A player is taken only from the hub, the overworld or a cave, and only while alive and in neither creative nor god mode, with no open trade, no duel, no guild vault operation under way, and not inside a tower run or holding a base in a [base defence](../world/base-defence.md).
4. **Fight**: fifteen minutes on one of four arenas, so at most four wars run at once. An arena is taken when a challenge is accepted: unanswered challenges hold none, and accepting while all four are taken is refused and leaves the challenge open.
5. **End**: the first guild to 600 points wins; at the time limit the higher score wins. A war whose guild is disbanded, or that nobody is left in, is cancelled and counts for nothing. When only one side has nobody left on the field, the other wins 30 seconds later with the renown of a normal win, whatever the score; it also wins if the score or the clock ends the fight within those 30 seconds. A fighter whose connection dropped and who comes back online in that time, free to go, is taken back to their camp, which stops the countdown; one who was downed still waits out the rest of the respawn. Someone who pressed Leave or left the guild cannot come back.

## Score

- Three flags: centre, north and south. A side standing alone on one for five seconds takes it. A contested flag does not change hands.
- Each held flag gives one point every five seconds.
- Bringing an enemy down gives five points. A downed fighter stands up at their camp after ten seconds.

The panel at the top of the screen shows both scores, the three flags, the time left and the respawn wait. A square marks a flag of your guild, a triangle an enemy flag and a ring a free one, with the flag's name under it; the same shapes stand on the ground. Players are told apart by the guild tag over their name.

## Rules on the field

The duel rules ([duels.md](duels.md)) apply for the whole war.

- Damage uses the normal stats times `ActiveDuel.DamageFactor`. Only the other side can be hit, and only while both stand. A shot still in the air when the war ends or its owner is down hits nothing.
- Nobody dies, gear does not wear, consumables and pickups do nothing, and there is no Power, Potential, mastery, gold, codex or bounty progress.
- Whatever a fighter had put on the other side (burning, bleeding and the like) ends when they leave the field.
- Fighters start with full health, mana and stamina and no status effects.
- A fighter who stands up, at the start and after being downed, is protected for 4 seconds; see [death-and-leaving.md](../gameplay/death-and-leaving.md).
- `/heal`, `/feed`, `/effect`, `/god` and `/gamemode` are refused on a fighter.

## Getting out

The end of the war, **Leave**, disconnecting, leaving the guild, disbanding it and a server restart all put the player back where and as they were before the war. While they are on the field every save holds the values from before it. A running war is not saved: a restart cancels it.

## Renown

A war gives renown to the guild and nothing else: 20 for a win, 5 for a loss, and 5 to each side of a tie. A guild scores at most three wars a day, and at most one a day against the same guild; days start at 00:00 UTC. The guild directory shows each guild's renown.

Results are saved in `guild_war_results` and renown on `guilds`.

## Network

`GuildWarCommand` (`0x7100`) carries an intent: challenge, accept, decline, sign up or leave. `GuildWarChangedEvent` (`0x7900`) is pushed on every change and once a second, and answers a refused command. The server decides every hit, flag, score and clock.

## Screenshots

`CARBON_WAR=challenge:<tag>|accept|signup` makes the desktop client drive a war with real requests; `accept` and `challenge` also sign up when asked. `CARBON_WAR_SHOT=challenge|fight|result` holds the capture until the war reaches that point.
