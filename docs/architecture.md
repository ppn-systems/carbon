# World composition

How the server's `AuthoritativeWorld` is put together ([ADR-111](adr/ADR-111-world-features-as-classes.md)). For layers and projects see [`ARCHITECTURE.md`](../ARCHITECTURE.md).

## Features

A feature is a class in `server/Carbon.Application/World/<Feature>/` and the only writer of its state. The world creates it, calls it at its step of the tick and forwards its ports to it (`AuthoritativeWorld.Features.cs`). A feature takes the services it uses in its constructor, never the world or the world directory. The tower and the rifts share `Arenas/ArenaGrounds`: raising a wave, sweeping a square and sending players home.

## What a feature asks of the world

The narrow interfaces are in `World/Hosting/`. Reuse one before adding another, and add one only for a need none of them covers. All are called under the world lock except `ISlotSender`.

| Interface | What it does | Served by |
| :--- | :--- | :--- |
| `IWorldClock` | Reads the current tick and whether commands are draining | world |
| `ICharacterChanges` | Marks a character changed | world |
| `IBagLocks` | Says whether a bag is frozen | world |
| `ISlotSender` | Sends changed slots at once, after the lock | world |
| `ISystemNotices` | Queues a system notice | world |
| `IPlayerDeeds` | Counts deeds for achievements and quests | world |
| `IPlayerFates` | Kills, respawns, and makes monsters forget a fallen player | world |
| `IPlayerHitReactions` | Applies what a blow does beyond damage | world |
| `IToolWear` | Wears the held item | world |
| `INearbyViewers` | Finds who sees a place | world |
| `IMonsterBinding` | Registers monsters just spawned | world |
| `IEventBoss` | Says whether a monster is the event boss | world |
| `IPowerAwards` | Gives power and potential for something a player did | `PowerAwardService` |
| `ICastInterrupt` | Cancels a fishing cast | `FishingService` |
| `IRiders` | Says whether a player rides or sails | world |
| `ISaplingPlanting` | Plants a sapling | world |
| `IReservedGround` | Says whether building is forbidden on a tile | world |
| `ISpawnedMonsterRules` | Says what a new monster is to the world, and announces a boss | world |
| `IMonsterBlowReactions` | Answers a monster's blow beyond its damage | world |
| `IDuelStrikes` | Lands a blow on a duel opponent | world |
| `IKillClaims` | Takes the blows and kills that other rules pay | world |
| `IKillSharing` | Shares a monster's worth with a party and a taming | world |
| `IKillSpoils` | Gives what a kill leaves besides its loot table | world |
| `IOwedTransfers` | Adds characters that left before they could be saved | world |
| `IRain` | Says whether it rains | `WeatherService` |
| `IFishedMaps` | Gives a catch its chance at a treasure map | `TreasureService` |

Items reach the ground through `GroundLootService` and staged slot changes through `OutboundTickBuffer`, which features take directly.
