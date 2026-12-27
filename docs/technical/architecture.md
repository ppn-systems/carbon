# World composition

How the server's `AuthoritativeWorld` is put together ([ADR-111](../adr/ADR-111-world-features-as-classes.md)). For layers and projects see [`ARCHITECTURE.md`](../../ARCHITECTURE.md).

## Features

A feature is a class in `server/Carbon.Application/World/<Feature>/` and the only writer of its state. The world creates it, and calls it at its step of the tick; a player's request reaches it through its own port and handler class. A feature takes the services it uses in its constructor, never the world or the world directory. The tower and the rifts share `Arenas/ArenaGrounds`: raising a wave, sweeping a square and sending players home.

## What a feature asks of the world

A feature that needs what one class owns takes that class. A narrow interface in `World/Hosting/` exists for several consumers or a construction cycle ([ADR-130](../adr/ADR-130-the-world-lends-itself-to-nobody.md) D2); some of those below still have one consumer. Where two features need each other, one takes a `Late<T>`. A need with several owners is a small sealed class in the folder of the feature that asks, which takes exactly the services it calls: `BagLocks`, `PlayerVehicles`, `WornGear`, `PlayerDeeds`, `TowerPayout`, `StoredBests`, `KillClaims`, `KillSpoils`, `BlowToll`, `PlayerHarm`, `LifeSteal`, `ThornsReflection`, `SurvivedBlow`, `MonsterAggro`, `RecentHurters`, `KillPower`, `KillLoot`, `WornPieceDrop`, `KillCredit`, `KillAnnouncement`, `PartyNearby`, `PartyGold`, `PartyVitals`, `SpawnedMonsterRules`, `PlayerRevival`, `FallSettlement`, `FallenBody`, `DeathEndings`, `DeathGold`, `DeathNotice`, `RevivalPrice`, `Respawn`, `BoutStrike`, `BoutPulse`, `BoutDefeat`, `DuelReadying`, `PlayerPulses`, `MonsterPulses`, `OwnerStatusSync`, `ShotPath`, `ShotAfflictions`, `ShotOnMonster`, `ShotOnOpponent`, `ShotOnPlayer`, `BoutExits`, `CryptBossLock`, `ReservedGround`, `SaplingPlanting` and `WorldPopulation`. All are called under the world lock, except `PartyVitals`, which is called from outside it and takes it itself.

| Interface | What it does | Served by |
| :--- | :--- | :--- |
| `IWorldClock` | Reads the current tick and whether commands are draining | `WorldTickClock` |
| `ICharacterChanges` | Marks a character changed | `CharacterChanges` |
| `IWornGear` | Recomputes stats and shows changed gear | `WornGear` |

Items reach the ground through `GroundLootService` and staged slot changes through `OutboundTickBuffer`, which features take directly. What lies on the ground is `GroundLootBook`'s to know.
