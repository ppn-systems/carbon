# Rifts

A timed run for one player or a small party (`RiftRules.MaxMembers`): rooms of monsters (`RiftRules.MonsterRooms`), then a boss, under two random rules ([ADR-106](../adr/ADR-106-party-rifts.md), [ADR-189](../adr/ADR-189-a-rift-for-one.md)).

## Opening a run

- The **Rift Keeper** stands in Skyhaven, near the Tower Keeper.
- Someone in **no party** opens a tier for themselves. A party **leader** opens one for the party: every member who is in Skyhaven is offered it, and has `rift.json:offerSeconds` to agree. A leader with nobody else of the party in Skyhaven opens a rift for one. A member who does not lead cannot open; leaving the party lets them go alone.
- The first page of the window shows who would go, what the chosen tier gives and what waits inside. The button is off, with the reason above it, for a member who does not lead.
- The window shows the tier, the monster level, both rules and who has agreed, **before** anyone agrees.
- Where two or more were asked, the run starts when `RiftRules.MaxMembers` have agreed, or when everyone offered has answered, or when the time runs out, with at least `RiftRules.PartyAgreed` agreed. If the leader declines, or too few agree, the offer is cancelled. A closing server cancels every offer that still waits, while a party already setting out goes on.
### A rift for one

- Opening does not agree. The window shows the tier and both rules with **Enter the rift** and **Not now**; nothing starts by itself. When `rift.json:offerSeconds` run out the offer is over, and the two rules are held as for a party.
- The run is that character's own. Nothing that happens to a party ends it or adds to it: joining a party during the run changes nothing, and nobody joins the run. Joining a party while the offer still waits ends the offer.
- Monsters are weaker: `RiftRules.SoloHealth` of their health and `RiftRules.SoloDamage` of their damage. The clock, the death penalty, the rooms, the rules and the monster counts are the same, and so is the reward, within the same daily limit (`rift.json:dailyRewards`).

### Members of a party's offer

- A member who reconnects or leaves Skyhaven during an offer has to agree again. While an asked member is gone (out of Skyhaven or the party, or offline) they count as one who declined. If the leader leaves the party, the offer is cancelled.
- The two rules of a refused or abandoned offer are **held** for `rift.json:heldModifierSeconds` for everyone who was offered them, so asking again does not reroll them. Clearing a run releases them. When companions change, the leader's own held pair wins; if the leader holds none, the most recently drawn pair among the members is used.

| Offer | Room |
| --- | --- |
| ![The offer](../screenshots/gameplay/rift-offer.png) | ![A room](../screenshots/gameplay/rift-room.png) |
| **Boss** | **Result** |
| ![The boss](../screenshots/gameplay/rift-boss.png) | ![The result](../screenshots/gameplay/rift-result.png) |

## Tiers

There are `RiftRules.MaxTier` tiers, with monsters from `RiftRules.FirstLevel` to `RiftRules.LastLevel`. Each character has its own best cleared tier and may open, or agree to, at most that tier plus one. Monsters have more health for each member beyond the first (`RiftRules.HealthPerExtraMember`); a [run for one](#a-rift-for-one) is scaled down.

Each band of tiers has its own boss (`rift.json:bands.boss`). Minions a boss calls have the boss's level, count as monsters of the room (the boss room is not cleared while they live) and pay nothing.

## In the rift

- Each run has its own zone, and there are only so many (`RiftArenaLayout.ZoneCount`); one run more is told every rift is in use. A zone nobody is in costs nothing.
- The run has a clock (`rift.json:runSeconds`). After the last monster of a room falls the members stay there for `RiftRules.LastBlowSeconds`, so that the blow is seen, and the clock stands still. They then move on, and the next room's monsters appear `RiftRules.BreakSeconds` later.
- **Death** raises the player in the current room after `rift.json:respawnSeconds`, with full health, and takes `rift.json:deathPenaltySeconds` off the clock. No gold or items are lost and there is no death screen: the character lies on the floor until it is raised, also after a reconnect.
- The run is lost when the clock reaches zero.
- A disconnected member has `rift.json:reconnectSeconds` to come back to the current room. After that they are sent to Skyhaven and the others go on.
- A party's run ends for everyone if the party disbands. It goes on if the party lapses with the seat of a member who was disconnected. Leaving or being removed from the party does not take a member out of a run already started, and nobody can be added to it.
- Nothing can be built, dropped or rested in, and no one rides. Monsters give no gold, items, power, experience, quest or achievement progress, event tokens or taming. Clearing the run counts toward a quest that asks for a rift tier ([quests](quests.md)). Pets stay outside.
- After the boss falls the members stay in its room for `RiftRules.FarewellSeconds` and then go home, where the result window opens. The reward is already safe at the moment of the kill: leaving (which goes home at once), losing the connection or closing the game loses nothing and pays nothing twice. Nothing can go wrong in these seconds: the rules of the run and the clock no longer apply, and a fallen member stands up.
- Every way a run ends returns the players to Skyhaven, alive, with nothing lost. A server restart does the same.

## Rules

| Rule | Effect |
| --- | --- |
| Volatile | A dying monster explodes: `RiftRules.ExplosionShare` of maximum health to those within `RiftRules.ExplosionTiles`. |
| Bodyguards | The boss brings more elite guards (`RiftRules.Bodyguards`). |
| Toxic floor | Pools in every room (`RiftArenaLayout.PoolCount`) take `RiftRules.PoolShare` of maximum health each second. |
| Swift | Monsters move faster (`RiftRules.SwiftSpeed`). |
| Withering | All healing is weaker (`RiftRules.WitheredHealing`). |
| Frenzied | Monsters deal more damage (`RiftRules.FrenziedDamage`). |
| Fortified | Monsters have more health (`RiftRules.FortifiedHealth`). |
| Regenerating | Wounded monsters regain `RiftRules.RegenShare` of their health each second, the boss `RiftRules.BossRegenShare`. |
| Vampiric | A monster heals by the damage it deals (`RiftRules.VampiricShare`). |
| Swarming | More monsters in every room (`RiftRules.SwarmingCount`). |

## Reward

- Defeating the boss pays **gold** to every member still in the run: worth hunting time at the tier's level (`RiftRewardModel.HuntingHours`), and `rift.json:bonusPercent` more with at least `rift.json:bonusSecondsLeft` left on the clock.
- A member who is disconnected when the boss falls, inside `rift.json:reconnectSeconds`, gets the tier then and the gold when they are back, as long as the server has not restarted.
- Rewards per character per UTC day are limited (`rift.json:dailyRewards`). A run after that still counts toward the best tier.
- The gold is recorded as `CurrencyReason.Rift`.
- Gold is never dropped: with no room in a member's wallet it waits like that of a disconnected member and is paid as soon as there is room. The clear counts, the day's reward is used and the shards arrive; a notice tells the member once. Waiting gold is lost on a server restart.

## Rift shards ([ADR-120](../adr/ADR-120-lasting-rift-rewards.md))

- A **paid** clear also gives rift shards, more for higher tiers (`RiftRules.ShardsFor`), inside the same daily limit.
- The **first clear** of a tier (above the character's best) gives more shards (`RiftRules.FirstClearShards`), and an Ancient Enchanting Scroll at every `RiftRules.ScrollEveryTiers` tiers. It is given once, also after the day's rewards are used up.
- The items go into the bag. When not all of them fit, the bag is locked, or the member is disconnected, all of them arrive as a [letter](../social/mail.md) from the Rift Keeper.
- The result window lists what was given.
- At the alchemy table shards become an Ancient Enchanting Scroll, rough gems, a bronze drum or a tier III gem of a chosen colour (the recipes in `recipes.json` that take `rift_shard`).
- The first clear of a tier counts toward the rift achievements (`achievements.json`).

## Data

- `resources/config/rift.json` is server-only: the clock, the waits, the daily limit, the gold of each tier and the monsters of each band of tiers.
- Table `rift_progress` keeps, per character, the best tier and the day's reward count; it is written before a reward letter is sent and before the bag and wallet it paid into. While it cannot be written, the character is not saved and waiting gold is not paid, so a restart can lose a reward but never pays it twice. Offers and runs are not stored.
- Packets: `ViewRift` (`0x6102`), `OpenRift` (`0x6104`), `AnswerRift` (`0x6106`) and `LeaveRift` (`0x6108`, all client) and `RiftChangedEvent` (`0x6900`, server).
- Balance: the "Rifts" table of [the balance report](../balance/balance-report.md).
