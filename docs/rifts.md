# Party rifts

A timed run for two to four party members: three rooms of monsters, then a boss, under two random rules ([ADR-106](adr/ADR-106-party-rifts.md)).

## Opening a run

- The **Rift Keeper** stands in Skyhaven, near the Tower Keeper.
- The party **leader** opens a tier at the keeper. Every party member who is in Skyhaven is offered it, and has 30 seconds to agree.
- The window shows the tier, the monster level, both rules and who has agreed, **before** anyone agrees.
- The run starts when four have agreed, or when everyone offered has answered, or when the time runs out, with at least two agreed. If the leader declines, or fewer than two agree, the offer is cancelled.
- A member who reconnects or leaves Skyhaven during an offer has to agree again.
- The two rules of a refused or abandoned offer are **held** for ten minutes for everyone who was offered them, so asking again does not reroll them. Clearing a run releases them. When companions change, the leader's own held pair wins; if the leader holds none, the most recently drawn pair among the members is used.

| Offer | Room |
| --- | --- |
| ![The offer](screenshots/rifts/offer-vi.png) | ![A room](screenshots/rifts/room-vi.png) |
| **Boss** | **Result** |
| ![The boss](screenshots/rifts/boss-vi.png) | ![The result](screenshots/rifts/result-vi.png) |

## Tiers

Twenty tiers, monsters from level 10 to level 100. Each character has its own best cleared tier and may open, or agree to, at most that tier plus one. Monsters have 60% more health for each member beyond the first.

## In the rift

- Eight runs can be under way at once, each in its own zone; a ninth is told every rift is in use.
- The run has a 15-minute clock. The next room opens a moment after the last monster of a room falls.
- **Death** raises the player in the current room after 10 seconds, with full health, and takes 30 seconds off the clock. No gold or items are lost and there is no death screen: the character lies on the floor until it is raised, also after a reconnect.
- The run is lost when the clock reaches zero.
- A disconnected member has 60 seconds to come back to the current room. After that they are sent to Skyhaven and the others go on.
- The run ends for everyone if the party disbands. Leaving or being removed from the party does not take a member out of a run already started, and nobody can be added to it.
- Nothing can be built, dropped or rested in, and no one rides. Monsters give no gold, items, power, experience, quest or achievement progress, event tokens or taming. Clearing the run counts toward a quest that asks for a rift tier ([quests](quests.md)). Pets stay outside.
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

## Data

- `resources/config/rift.json` is server-only: the clock, the waits, the daily limit, the gold of each tier and the monsters of each band of five tiers.
- Table `rift_progress` keeps, per character, the best tier and the day's reward count. Offers and runs are not stored.
- Packets: `RiftCommand` (`0x4084`, client) and `RiftStatus` (`0x4085`, server).
- Balance: the "Party rifts" table of [the balance report](balance/balance-report.md).
