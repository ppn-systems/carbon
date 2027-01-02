# ADR-225: A tower without a top

- **Date**: 2027-01-02
- **Status**: Proposed
- **Amends**: [ADR-095](ADR-095-challenge-tower.md) (D1, D3, D5, D7, D8)
- **Scope**: `contracts/`, `engine/Carbon.Economy`, `engine/Carbon.Items`, `server/`, `app/`, `resources/config/tower.json`

## Context

The tower ends at floor 30, after which a strong character has nothing left to climb. Between two floors a climber waits 10 seconds whether they need the rest or not. The owner asked for a tower without a limit, a way to skip the wait, and a better looking window.

## Decision

- **D1 — No last floor.** Floors 1 to 30 stay as they are. Floor 30 is the crown: it gives its achievement and title, and the climb goes on. From floor 31 the six bands come round again with their monsters and bosses.
- **D2 — What makes it harder.** Above the crown the monsters' level rises as before up to the highest level the game's rules know, and with every floor their health and damage grow by a share of `tower.json:endless` on top of the floor before. The time for a floor stays 180 seconds, so everyone meets their floor.
- **D3 — Where to start.** As before on floor 1 or after any passed fifth floor, without an upper end.
- **D4 — Rewards above the crown.** The weekly rewards of floors 5 to 30 stay. Each fifth floor above 30 pays once for ever, when it is first passed: gold and materials worth about half an hour of hunting at the crown's level, a little more each time up to a bound in `tower.json:endless`. They are claimed at the Tower Keeper. A weekly reward without an end would make the tower the only income worth having.
- **D5 — Go on at once.** A climber in the rest may ask for the next floor: `StartNextTowerFloor` (`0x612A`), answered with `TowerChangedEvent`. The rest of 10 seconds stays for who wants it. Nothing else is skipped.
- **D6 — How a run ends.** By a fall, by time, by leaving or by staying away. Reaching a top no longer ends it, so `TowerEndReason.Completed` and the farewell go. Every passed floor is kept, however the run ends.
- **D7 — On the wire and in the store.** Floors are sent as `ushort`. `tower_progress` gains the highest floor above the crown that was paid. No version is raised.

## Alternatives considered

- **Weekly rewards for every fifth floor.** Rejected, see D4.
- **No rest at all.** Rejected: health and mana are not refilled, and the rest is when potions and skills come back.
- **Start the next floor by itself when health is full.** Rejected: the player should choose.
- **A ranking of the highest floors.** Left for later; the stored floor is enough for it.

## Consequences

- A long run holds one of the 16 arenas longer than before.
- An old world's `tower_progress` is not carried over.
