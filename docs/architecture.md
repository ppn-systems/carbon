# World composition

How the server's `AuthoritativeWorld` is put together ([ADR-111](adr/ADR-111-world-features-as-classes.md)). For layers and projects see [`ARCHITECTURE.md`](../ARCHITECTURE.md).

## Features

A feature is a class in `server/Carbon.Application/World/<Feature>/` and the only writer of its state. The world creates it, calls it at its step of the tick and forwards its ports to it (`AuthoritativeWorld.Features.cs`). A feature takes the services it uses in its constructor, never the world or the world directory. The tower and the rifts share `Arenas/ArenaGrounds`: raising a wave, sweeping a square and sending players home.

## What a feature asks of the world

A feature that needs what one class owns takes that class. A narrow interface in `World/Hosting/` exists for several consumers or a construction cycle ([ADR-130](adr/ADR-130-the-world-lends-itself-to-nobody.md) D2); several of those below still have one consumer and are served by the world. Where two features need each other, one takes a `Late<T>`. All are called under the world lock.

| Interface | What it does | Served by |
| :--- | :--- | :--- |
| `IWorldClock` | Reads the current tick and whether commands are draining | `WorldTickClock` |
| `ICharacterChanges` | Marks a character changed | `CharacterChanges` |
| `IBagLocks` | Says whether a bag is frozen | world |
| `IPlayerDeeds` | Counts deeds for achievements and quests | world |
| `IPlayerFates` | Kills, respawns, and makes monsters forget a fallen player | world |
| `IPlayerHitReactions` | Applies what a blow does beyond damage | world |
| `IMonsterBinding` | Registers monsters just spawned | world |
| `ISaplingPlanting` | Plants a sapling | world |
| `IReservedGround` | Says whether building is forbidden on a tile | world |
| `ISpawnedMonsterRules` | Says what a new monster is to the world, and announces a boss | world |
| `IMonsterBlowReactions` | Answers a monster's blow beyond its damage | world |
| `IKillClaims` | Takes the blows and kills that other rules pay | world |
| `IKillSharing` | Shares a monster's worth with a party and a taming | world |
| `IKillSpoils` | Gives what a kill leaves besides its loot table | world |
| `IRain` | Says whether it rains | `WeatherService` |
| `IFishedMaps` | Gives a catch its chance at a treasure map | `TreasureService` |
| `IGuardedMonsters` | Says whether a monster guards a treasure | `TreasureService` |
| `IPlayerVehicles` | Says whether a boat or a mount carries a player | world |
| `IBaseDefenders` | Says whether a player is holding a base against a battle | `BaseDefenceService` |
| `IGatedSaves` | Saves everything unsaved in one pass | world |
| `IWornGear` | Recomputes stats and shows changed gear | world |
| `IBoutExits` | Takes a player out of a duel or war | world |
| `IArenaFallen` | Handles a death in the tower or a rift | world |
| `IMonsterPulses` | Credits damage pulses on a monster | world |
| `IWorldPopulation` | Fills in the content around a position | world |
| `IGameModes` | Switches survival and creative mode | `CreativeModeService` |
| `ICreativeMarks` | Remembers who plays in creative mode | `AchievementRecorder` |

Items reach the ground through `GroundLootService` and staged slot changes through `OutboundTickBuffer`, which features take directly.
