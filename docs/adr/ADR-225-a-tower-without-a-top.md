# ADR-225: A tower without a top

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-095](ADR-095-challenge-tower.md) (D1, D3, D5, D7, D8)
- **Amended by**: [ADR-230](ADR-230-a-bag-to-open.md) (D4, D5, D9)
- **Scope**: `contracts/`, `engine/Carbon.Economy`, `engine/Carbon.Items`, `server/`, `app/`, `resources/config/`

## Context

The tower ends at floor 30. To reach monsters of level 100 there, the level jumps by more than three with every floor. Its rewards are the same each week and come back every Monday. Between two floors a climber waits 10 seconds whether they need the rest or not. The owner asked for a tower without a limit that grows harder bit by bit, rewards by luck with gems among them that are earned once by passing, a way to skip the wait, and a better looking window.

## Decision

- **D1 — No last floor.** The climb goes on as long as the climber wins. The six bands of monsters and bosses change every five floors and come round again after thirty.
- **D2 — One level a floor.** The monsters of a floor have its number plus four as their level: 5 on floor 1, 34 on floor 30, 100 on floor 96. Beyond the highest level the rules know, health and damage grow by a small share with every floor (`tower.json:growth`). No floor is easier than the one before. A floor keeps its 180 seconds.
- **D3 — Where to start.** On floor 1 or after any passed fifth floor.
- **D4 — A floor pays once.** The weekly rewards go. Passing a floor for the first time pays some gold. Passing a fifth floor for the first time also opens a chest: a few things rolled from the table of that height in `tower.json`, among them enchant scrolls, ingots, lucky tickets, rough gems and gems. Every tenth floor's chest holds a gem for certain, of a higher level the higher the floor. A floor passed before pays nothing.
- **D5 — Paid at once.** The reward comes the moment the floor is passed. What the bag or the wallet cannot hold waits at the Tower Keeper. The roll belongs to the character and the floor, from the secret key that outlives a restart, so trying again changes nothing.
- **D6 — Go on at once.** A climber in the rest may ask for the next floor: `StartNextTowerFloor` (`0x612A`), answered with `TowerChangedEvent`. The rest of 10 seconds stays for who wants it.
- **D7 — How a run ends.** By a fall, by time, by leaving or by staying away. `TowerEndReason.Completed` and the farewell go. Every passed floor is kept.
- **D8 — On the wire and in the store.** Floors are sent as `ushort`. The week and the mask of `tower_progress` give way to the floors paid and what waits at the keeper. No version is raised.
- **D9 — What the window tells.** For a chosen floor the monsters' level beside the climber's own stage, whether a boss waits, and what a chest of that height can hold, without the chances. The monsters themselves stay unknown until they stand there.

## Alternatives considered

- **Rewards every week as well.** Rejected by the owner: who has passed a floor has had its reward.
- **Keep floors 1 to 30 and grow only above.** Rejected: the steep part is what the owner objects to.
- **No rest at all.** Rejected: health and mana are not refilled, and the rest is when skills come back.
- **A ranking of the highest floors.** Left for later.

## Consequences

- The tower is no longer an income of every week, only a road with a reward at each step.
- Floor 30 is as hard as floor 10 was. Quests that ask for a floor become easier; achievements get floors further up.
- An old `tower_progress` is not carried over.
