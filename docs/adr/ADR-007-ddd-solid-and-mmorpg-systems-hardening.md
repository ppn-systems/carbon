# ADR-007: DDD, SOLID Hardening, Thread Safety, and MMORPG System Completeness

- **Date**: 2026-11-26
- **Status**: Accepted
- **Amended by**: [ADR-111](ADR-111-world-features-as-classes.md) — world features are classes, not partial files
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `tests/`

## Context

After [ADR-006](ADR-006-rpg-progression-equipment-ground-loot-and-skills.md), an audit uncovered parallel item `switch` tables, enhancement packed into `ItemSlot.InstanceId`, a monolithic `IAuthoritativeWorld` and `AuthoritativeWorld`, off-lock scratch list races, unsynchronized client socket/render mutations, and missing loot/combat/HUD polish.

## Decision

- **Rich Engine Domain Models (`engine/Carbon.Items`):** Store combat/harvest/armor/consumable attributes on `ItemArchetype`, actor specs in `WorldActorCatalog`, and `SkillSpec` definitions for progression; move enhancement to `ItemSlot.UpgradeLevel` with `InventoryBinaryCodec` v2 (backward-compatible v1 load) and enforce `MaxStackSize == 1` + `PlayerInventoryLayout.TryCraftInBag`.
- **Protocol & Port Segregation:** Append vitals/hotbar fields to `CharacterEnterWorld` (`[SerializeOrder(11..21)]`), `MaxHealth` to `EntityEquipmentChanged` (`[SerializeOrder(8)]`), `OpStatus.EnhancementFailed`/`InventoryFull`, and shared `AbilityInputEncoding`. Split `IAuthoritativeWorld` into `IWorldSessionGateway`, `IWorldEntityCommandSink`, `IWorldInventoryService`, `IWorldMapService`, and `IWorldSimulationLoop`; remove `Carbon.Handlers -> Carbon.Application`; split `AuthoritativeWorld` into partial files with `[ThreadStatic]` scratch lists, drained `EntityDespawnedEvent`, and deferred DB byte serialization.
- **MMORPG Gameplay & HUD:** Place `LootDrop` on non-solid `LootLayer` trigger colliders with stack merge, partial pickup, and owner grace; resolve immediate sanctuary respawn with aggro clear; enforce LoS raycasts, `ReturnHome` evade immunity, separate potion cooldown, kit checks, prop respawn broadcasts, `[Tab]` target lock, and a 3-pass Z-ordered collision-free HUD.
