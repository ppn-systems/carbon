# Rifts

A timed run for one to four: three rooms of monsters, then a boss, under two random rules ([ADR-106](../adr/ADR-106-party-rifts.md), [ADR-189](../adr/ADR-189-a-rift-for-one.md)).

## Opening a run

- The **Rift Keeper** stands in Skyhaven, near the Tower Keeper.
- Someone in **no party** opens a tier for themselves. A party **leader** opens one for the party: every member who is in Skyhaven is offered it, and has 30 seconds to agree. A leader with nobody else of the party in Skyhaven opens a rift for one. A member who does not lead cannot open; leaving the party lets them go alone.
- The first page of the window shows who would go, what the chosen tier gives and what waits inside. The button is off, with the reason above it, for a member who does not lead.
- The window shows the tier, the monster level, both rules and who has agreed, **before** anyone agrees.
- Where two or more were asked, the run starts when four have agreed, or when everyone offered has answered, or when the time runs out, with at least two agreed. If the leader declines, or fewer than two agree, the offer is cancelled. A closing server cancels every offer that still waits, while a party already setting out goes on.
### A rift for one

- Opening does not agree. The window shows the tier and both rules with **Enter the rift** and **Not now**; nothing starts by itself. After 30 seconds the offer is over, and the two rules are held as for a party.
- The run is that character's own. Nothing that happens to a party ends it or adds to it: joining a party during the run changes nothing, and nobody joins the run. Joining a party while the offer still waits ends the offer.
- Monsters have 80% of the health and deal 55% of the damage. The clock, the death penalty, the rooms, the rules and the monster counts are the same, and so is the reward, within the same five a day.

### Members of a party's offer

- A member who reconnects or leaves Skyhaven during an offer has to agree again. While an asked member is gone (out of Skyhaven or the party, or offline) they count as one who declined. If the leader leaves the party, the offer is cancelled.
- The two rules of a refused or abandoned offer are **held** for ten minutes for everyone who was offered them, so asking again does not reroll them. Clearing a run releases them. When companions change, the leader's own held pair wins; if the leader holds none, the most recently drawn pair among the members is used.

| Offer | Room |
| --- | --- |
| ![The offer](../screenshots/gameplay/rift-offer.png) | ![A room](../screenshots/gameplay/rift-room.png) |
| **Boss** | **Result** |
| ![The boss](../screenshots/gameplay/rift-boss.png) | ![The result](../screenshots/gameplay/rift-result.png) |

## Tiers

Twenty tiers, monsters from level 10 to level 100. Each character has its own best cleared tier and may open, or agree to, at most that tier plus one. Monsters have 60% more health for each member beyond the first; a [run for one](#a-rift-for-one) is scaled down.

Each band of five tiers has its own boss: Gnoll Warchief (1–5), Glacial Titan (6–10), Elder Rootwarden (11–15) and Crimson Overlord (16–20). Minions a boss calls have the boss's level, count as monsters of the room (the boss room is not cleared while they live) and pay nothing.

## In the rift

- Thirty-two runs can be under way at once, each in its own zone; one more is told every rift is in use. A zone nobody is in costs nothing.
- The run has a 15-minute clock. After the last monster of a room falls the members stay there for 2 seconds, so that the blow is seen, and the clock stands still. They then move on, and the next room's monsters appear 3 seconds later.
- **Death** raises the player in the current room after 10 seconds, with full health, and takes 30 seconds off the clock. No gold or items are lost and there is no death screen: the character lies on the floor until it is raised, also after a reconnect.
- The run is lost when the clock reaches zero.
- A disconnected member has 60 seconds to come back to the current room. After that they are sent to Skyhaven and the others go on.
- A party's run ends for everyone if the party disbands. Leaving or being removed from the party does not take a member out of a run already started, and nobody can be added to it.
- Nothing can be built, dropped or rested in, and no one rides. Monsters give no gold, items, power, experience, quest or achievement progress, event tokens or taming. Clearing the run counts toward a quest that asks for a rift tier ([quests](quests.md)). Pets stay outside.
- After the boss falls the members stay in its room for 4 seconds and then go home, where the result window opens. The reward is already safe at the moment of the kill: leaving (which goes home at once), losing the connection or closing the game loses nothing and pays nothing twice. Nothing can go wrong in these seconds: the rules of the run and the clock no longer apply, and a fallen member stands up.
- Every way a run ends returns the players to Skyhaven, alive, with nothing lost. A server restart does the same.

## Rules

| Rule | Effect |
| --- | --- |
| Volatile | A dying monster explodes: 12% of maximum health to those within two tiles. |
| Bodyguards | The boss brings two more elite guards. |
| Toxic floor | Four pools in every room take 3% of maximum health each second. |
| Swift | Monsters move 30% faster. |
| Withering | All healing is halved. |
| Frenzied | Monsters deal 25% more damage. |
| Fortified | Monsters have 30% more health. |
| Regenerating | Wounded monsters regain 0.5% of their health each second, the boss 0.2%. |
| Vampiric | A monster heals by the damage it deals. |
| Swarming | 40% more monsters in every room. |

## Reward

- Defeating the boss pays **gold** to every member still in the run: about 20 minutes of hunting at the tier's level, and 20% more with five minutes or more left on the clock.
- A member who is disconnected when the boss falls, inside the 60 seconds, gets the tier then and the gold when they are back, as long as the server has not restarted.
- At most **five rewards per character per UTC day**. A run after that still counts toward the best tier.
- The gold is recorded as `CurrencyReason.Rift`.
- Gold is never dropped: with no room in a member's wallet it waits like that of a disconnected member and is paid as soon as there is room. The clear counts, the day's reward is used and the shards arrive; a notice tells the member once. Waiting gold is lost on a server restart.

## Rift shards ([ADR-120](../adr/ADR-120-lasting-rift-rewards.md))

- A **paid** clear also gives 1 + tier ÷ 5 (rounded down) rift shards, inside the same five rewards a day.
- The **first clear** of a tier (above the character's best) gives 3 more shards, and an Ancient Enchanting Scroll at tiers 5, 10, 15 and 20. It is given once, also after the day's rewards are used up.
- The items go into the bag. When not all of them fit, the bag is locked, or the member is disconnected, all of them arrive as a [letter](../social/mail.md) from the Rift Keeper.
- The result window lists what was given.
- At the alchemy table shards become: 12 → 1 Ancient Enchanting Scroll, 8 → 3 rough gems, 15 → 1 bronze drum, 40 → 1 tier III gem of a chosen colour.
- The first clear of a tier counts toward the rift achievements (tiers 5, 12 and 20).

## Data

- `resources/config/rift.json` is server-only: the clock, the waits, the daily limit, the gold of each tier and the monsters of each band of five tiers.
- Table `rift_progress` keeps, per character, the best tier and the day's reward count; it is written before a reward letter is sent. Offers and runs are not stored.
- Packets: `RiftCommand` (`0x6100`, client) and `RiftChangedEvent` (`0x6900`, server).
- Balance: the "Rifts" table of [the balance report](../balance/balance-report.md).
