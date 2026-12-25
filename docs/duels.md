# Duels

Two players fight by consent, and the loser loses nothing. The decision and its numbers are in [ADR-084](adr/ADR-084-consensual-duels.md), amended by [ADR-090](adr/ADR-090-duel-damage-factor.md); the timings and distances are constants in `server/Carbon.Application/World/Duels/ActiveDuel.cs` (the reach in `server/Carbon.Application/World/PlayerTrade/PairProximity.cs`).

## Flow

1. **Challenge** with the duel button on the player target frame, or `/duel <name>`. The other player accepts or declines from the notice above the minimap or from the chat line.
2. **Countdown**, then **fight** inside a ring around the midpoint of the two players.
3. **End**: the first to be brought to 1 HP loses. Running out of time is a draw. Staying outside the ring too long, disconnecting, changing zone or forfeiting is a loss.
4. **Restore**: health, mana, stamina and status effects of both go back to their values from before the countdown.

A duel is refused outside the overworld and caves, when the players are too far apart, when either is dead, in creative or god mode, trading, in combat or already in a duel, or has blocked the other, and after too many invitations in a minute.

## Rules while it runs

- A strike on the opponent uses the same stats, armour, evasion and critical rules as against a monster, times `ActiveDuel.DamageFactor`.
- Duel strikes reach the opponent only. Nobody else can hit, heal or affect either fighter.
- A monster hit, an admin command or a server shutdown cancels the duel with no winner. Both are restored first, and a monster hit then counts in full.
- Weapons and armour do not wear. There is no Power, Potential, mastery, gold, codex or bounty progress.
- Consumables, pickups, building, harvesting, trading and respec are unavailable.
- The death path never runs: no gold drops and nobody returns to a sanctuary.

The character is saved with the values from before the duel for as long as it runs, so a crash or a flush in the middle loses and gains nothing. Food and rest keep passing, and items or gold received meanwhile are kept. Duels are not recorded.

## Network

`DuelCommand` (`0x120B`) carries an intent: invite, accept, decline or forfeit. `DuelStatus` (`0x123D`) is pushed on every change and once a second. The server decides every hit, result and clock; the client counts down only to show them.

## Screenshots

`CARBON_DUEL=invite|invited|accept|forfeit` makes the desktop client drive a duel with real requests, for captures with two clients.
