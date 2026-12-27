# ADR-189: A rift for one

- **Date**: 2026-12-27
- **Status**: Accepted (by delegation of the owner, prompt 351)
- **Scope**: `engine/`, `server/`, `desktop/`, `contracts/`, `resources/`, `tools/`
- **Amends**: [ADR-106](ADR-106-party-rifts.md) (D1, D2, D4 and D7)

## Context

A rift needed a led party with at least two members in Skyhaven. A player on their own stood before the Rift Keeper and was told that only the leader may open one. The owner asks that one person can go too.

Three things made that more than one constant:

- An offer and a run were known by a party number, so a run without a party had no owner.
- The one who opens agreed by opening. Alone, the run would start before the two rules were seen, against ADR-106 D5.
- The monsters have the base health for one and 1.6 times that for two, so one person would need 1.25 times as long as each of two. Some tiers hold two members close to the clock.

## Decision

- **D1 — Who may open** (amends ADR-106 D1). Someone in no party opens a rift for themselves. The leader of a party opens for those of the party who are in Skyhaven; when no other member is there it is a rift for one. A member who does not lead may not open and is told that they can leave the party to go alone. A run is for one to four.
- **D2 — See the rules first.** In a rift for one, opening does not agree. The window shows the tier, both rules and the buttons "Enter the rift" and "Not now". Nothing starts by itself: after `offerSeconds` the offer is over and the pair is held, as for a refusal.
- **D3 — A party stays a party.** Where two or more were asked, at least two must agree and set out. The leader is never sent in alone because the others declined.
- **D4 — Whose rift it is** (amends ADR-106 D7). An offer and a run belong to a *group*: a party or one character (`RiftGroup` in the domain). A rift for one is not ended by anything that happens to a party: who joins one during the run stays in their own run and nobody can be added to it. Someone who joins a party while their own offer still waits loses that offer.
- **D5 — As hard for one as for each of two** (amends ADR-106 D4). Monsters of a run with one member have `RiftRules.SoloHealth` (0.8) times the base health and deal `RiftRules.SoloDamage` (0.55) times their damage; two to four members keep 1 + 0.6 health per member above one and full damage. A run whose members have dropped to one has the figure for one from the next room on. Clock, death penalty, rooms, rules and monster counts stay. The damage factor is needed: with health alone (0.8, full damage) one person fails the clock on eleven tiers, because a whole room's blows fall on them and feed the vampiric rule, and tier 1 with its deaths takes 1396 s of 900. With 0.55 every tier's fighting fits in 855 s (the longest 833 s) and tier 1 with its deaths takes 648 s. Health alone would have to fall to 0.5.
- **D6 — The simulator holds it.** `RiftRewardModel` measures every tier for one and for two members against the same limits; the report shows both and `rift-clock` names the count.
- **D7 — The same reward.** One person gets what each member of a party gets, inside the same five rewards a day.
- **D8 — Room for all** (amends ADR-106 D2). The rift world has 32 zones. A tick, a save and a start walk the runs under way, never the zones. Measured on the test world with nobody in a rift, 8 zones against 32: an empty tick takes about 21 µs and allocates nothing with either, and starting the world allocates about 20 MB with either.
- **D9 — Leaving and coming back.** As in a party: 60 seconds to come back while the clock goes on. Afterwards, or on leaving, the run is over and its zone is free at once.
- **Wire.** No new packet or field. `RiftError.NotEnoughMembers` (5) is retired; the number is not reused.

## Alternatives considered

- **A party of one made up by the server** (or a negative party number). Rejected: every place that asks the roster about a number would need to know which numbers are made up.
- **Opening agrees, with the rules shown during a countdown.** Rejected: the run would start on people who did not read the rules.
- **Keeping one person's health at 1.** Rejected: one needs a quarter longer than each of two, and tiers near the clock become impossible alone.

## Consequences

- One person can use every part of the rift. A party stays the better way: it is quicker and forgives a death.
- Four times as many zones exist; only the zones in use cost anything.
