# World composition

How the server's `AuthoritativeWorld` is put together ([ADR-111](adr/ADR-111-world-features-as-classes.md)). For layers and projects see [`ARCHITECTURE.md`](../ARCHITECTURE.md).

## Features

A feature is a class in `server/Carbon.Application/World/<Feature>/` and the only writer of its state. The world creates it, calls it at its step of the tick and forwards its ports to it (`AuthoritativeWorld.Features.cs`). A feature takes the services it uses in its constructor, never the world or the world directory. The tower and the rifts share `Arenas/ArenaGrounds`: raising a wave, sweeping a square and sending players home.

## What a feature asks of the world

A feature that needs what one class owns takes that class. A narrow interface in `World/Hosting/` exists for several consumers or a construction cycle ([ADR-130](adr/ADR-130-the-world-lends-itself-to-nobody.md) D2); some of those below still have one consumer. Where two features need each other, one takes a `Late<T>`. A need with several owners is a small sealed class in the folder of the feature that asks, which takes exactly the services it calls: `BagLocks`, `PlayerVehicles`, `WornGear`, `PlayerDeeds`, `TowerBests`, `StoredBests`, `KillClaims`, `KillSharing`, `KillSpoils`, `MonsterBlowReactions`, `MonsterAggro`, `MonsterPulses`, `SpawnedMonsterRules`, `PlayerRevival`, `ArenaFallen`, `BoutExits`, `CryptBossLock`, `ReservedGround`, `SaplingPlanting` and `WorldPopulation`. All are called under the world lock.

| Interface | What it does | Served by |
| :--- | :--- | :--- |
| `IWorldClock` | Reads the current tick and whether commands are draining | `WorldTickClock` |
| `ICharacterChanges` | Marks a character changed | `CharacterChanges` |
| `IRain` | Says whether it rains | `WeatherService` |
| `IFishedMaps` | Gives a catch its chance at a treasure map | `TreasureService` |
| `IGuardedMonsters` | Says whether a monster guards a treasure | `TreasureService` |
| `IBaseDefenders` | Says whether a player is holding a base against a battle | `BaseDefenceService` |
| `IWornGear` | Recomputes stats and shows changed gear | `WornGear` |
| `IGameModes` | Switches survival and creative mode | `CreativeModeService` |
| `ICreativeMarks` | Remembers who plays in creative mode | `AchievementRecorder` |

Items reach the ground through `GroundLootService` and staged slot changes through `OutboundTickBuffer`, which features take directly.
