# Duels

Two players fight by consent, and the loser loses nothing. The decision and its numbers are in [ADR-084](../adr/ADR-084-consensual-duels.md), amended by [ADR-090](../adr/ADR-090-duel-damage-factor.md); the timings and distances are constants in `server/Carbon.Application/World/Duels/ActiveDuel.cs` (the reach in `server/Carbon.Application/World/Pairs/PairProximity.cs`).

## Flow

1. **Challenge** with the duel button on the player target frame, or `/duel <name>`. The other player accepts or declines on the invitation card above the minimap or on the chat line. The challenger's card says it waits and takes the challenge back.
2. **Countdown**, then **fight** inside a ring around the midpoint of the two players.
3. **End**: the first to be brought to 1 HP loses. Running out of time is a draw. Staying outside the ring too long, disconnecting, changing zone or forfeiting is a loss.
4. **Restore**: health, mana, stamina and status effects of both go back to their values from before the countdown.

A duel is refused outside the overworld and caves, when the players are too far apart, when either is dead, in creative or god mode, trading, in combat, in a guild war or already in a duel, or has blocked the other, and after too many invitations in a short time.

## On screen

- **Invitation:** one card above the minimap, the same as for a trade request and a party invitation: who, what, the time left and the buttons. Only a few stand at once (`InvitationStack.Capacity`), in the order they came.
- **Banner:** from the countdown on, at the top centre: both names, both health bars running toward the middle and the clock between them. A flag button at the player's own end gives the duel up. Health is read from the players in view; an opponent out of view keeps the last value, dimmed.
- **Calls:** three, two and one, then the word for the start with the notice sound. Past the ring, one line and the seconds left to come back.
- **Ring:** a chalk line with low stakes. It draws itself from the fighters outward through the countdown, brightens where a fighter is within `DuelRingPresenter.NearTiles` of it, burns where one is past it and breaks up from the loser's side at the end. After dark the stakes give a faint light (not on Low).
- **Ending:** victory, defeat or draw on a plate under the banner for `DuelBoard.EndingSeconds`. Every other end and every refusal stays a notice.

With ReduceMotion nothing slides or grows, only fades. With ReduceFlashes the burning part of the ring does not pulse.

## Rules while it runs

- A strike on the opponent uses the same stats, armour, evasion and critical rules as against a monster, times `ActiveDuel.DamageFactor`.
- Duel strikes reach the opponent only. Nobody else can hit, heal or affect either fighter.
- A monster hit, an admin command or a server shutdown cancels the duel with no winner. Both are restored first, and a monster hit then counts in full.
- Weapons and armour do not wear. There is no Power, Potential, mastery, gold, codex or bounty progress.
- Consumables, pickups, building, harvesting, trading and respec are unavailable.
- The death path never runs: no gold drops and nobody returns to a sanctuary.

The character is saved with the values from before the duel for as long as it runs, so a crash or a flush in the middle loses and gains nothing. Food and rest keep passing, and items or gold received meanwhile are kept. Duels are not recorded.

## Network

The client sends an intent: `InviteToDuel` (`0x40E2`), `AcceptDuel` (`0x40E4`), `DeclineDuel` (`0x40E6`) or `ForfeitDuel` (`0x40E8`). `DuelChangedEvent` (`0x48E0`) is pushed on every change and once a second. The server decides every hit, result and clock; the client counts down only to show them.

The server tells only the two fighters. Bystanders see neither banner nor ring.

## Screenshots

`CARBON_DUEL` makes the desktop client drive a duel with real requests, for captures with two clients; the modes are in [tools/screenshots/README.md](../../tools/screenshots/README.md).
