# 181 — The engine and the drawing library keep only what a program runs

> **Type:** refactor
> **Scope:** `engine`, `graphics`, `contracts`
> **Depends on:** 135, 157, 160 (on master)
> **ADR:** none
> **Declared paths:**
> - `engine/**`
> - `graphics/**`
> - `contracts/Carbon.Contracts.Entities/AbilityInputEncoding.cs`
> - `server/Carbon.Application/World/Actors/**`
> - `server/Carbon.Application/World/Combat/PlayerDamageService.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Structures/SmartStructureBaker.Floors.cs`
> - `tools/benchmarks/**`
> - `tests/**`
> - `docs/**`

## Context

Several rules stand twice in the engine: once where the game runs them, and once in an older form that only tests still call. The older form is read, kept compiling and tested, and it answers differently.

- **A monster's attack.** `MonsterBrainSystem` with `AttackSystem` and the attack profiles decides when a monster strikes. `AiStateMachine.StepAttack` (`engine/Carbon.AI/Systems/AiStateMachine.cs`) still holds an attack clock of its own: wind-up, lunge, cooldown, retreat, `AiAttackReadyEvent`. `MonsterFactory` switches it off with `ExternalAttackControl: true`, nothing outside the tests reads the event, and the villagers `SettlementNpcSpawner.SpawnActor` makes have no aggro radius and no target layer, so they never reach the state.
- **The ray through a world.** `WorldSimulation.RaycastWorld`, `RaycastEntities`, `WorldSimulationRaycaster` and `WorldRaycastHit` are called by tests only. The game casts rays against `IWorldPhysics2D` and finds actors through the spatial grid.
- **The walls of a world.** `WorldSimulation.ObstacleGrid` is a second way to say what `WorldPhysics` says. Only tests set it; three systems still ask `WorldPhysics ?? ObstacleGrid`.
- **`SettlementNpcSpawner.SpawnActor`** has branches for monsters, though monsters come from `MonsterSpawnService`.
- **Names only tests use.** A scan for names that stand once in the product code found, beside read-only counters for tests: `CharacterProgressionPolicy.GetUnspentSkillPoints`, `TryGetSkillSpec`, `GetUpgradeCost`; `WorldActorCatalog.GetMonsterSpec`, `GetNpcSpec`; `PriceBook.GetIngredientValue`; `LuckyWheelOddsTable.GetProbability`; `HealthMath.AddMaxGrowth`; `Collider2D.CreateAabb`; `SpatialHashGrid2D.QueryAoiDiff`; `NeedsMemory.GetMemory`; `BiomeLocator.IsRepresentative`; `StructureCatalog.LoadFromFile`; `ScriptRuntime.LoadFromDocuments`; `MemoryConfigCacheStore`; `ChunkDelta.IsNoRoof`; `AbilityInputEncoding.EncodeMonsterProjectileCast`; the item ids in `StarterGameCatalog` and the skill ids in `SkillCatalog` that no product code reads; `TextRenderer`, `NineSliceRenderer`, `RectangleF.Intersects`, `ColorRgba.Blue` and `Green` in `graphics`.

Two faults stand in files this prompt owns. Both were found by reading; write the failing test first, and drop one that proves wrong.

- **An emptied crypt chest forgets its time.** `ChunkDeltaCodec.WriteChests` writes a chest that is empty and still carries `FilledAtUnixMs`, and `ReadChests` drops it because it is empty, although `ChunkDelta.SetChest` keeps it and ADR-126 D1 says the time counts. After a restart the server finds no record and fills a looted crypt chest at the next kill of the warden instead of after `cryptRefillHours`.
- **A prop on the client knows only what is left of it.** `ChunkDeltaPacketMapper.FromPacket` builds a state with the durability of the moment as the maximum and with harvest tier 1, and `ApplyTo` puts it over the prop the seed made. A bush that had been destroyed when the chunk arrived has a maximum of 1 when it grows back: a hit shows 0 damage and the health bar is wrong; a rock of a higher tier says the tool is good enough, or too weak, when it is not.

This branch starts from master with the approved prompt 157 merged in; its squash lands while you work. Prompts 183 (`Carbon.Prediction`, area of interest), 192 (`VillageMaterializer`, `CavePortalMaterializer`, `ProgressionConfig`) and 193 (`Carbon.Maps/Building`, `ChunkWorld2D`, `Carbon.Items`, `Carbon.Progression`) edit the engine at the same time: keep your edits in those files to what you remove, and leave every new member of theirs alone.

The scan matches words, not symbols, and was made on a trial merge at `16b8f615`. Check every name with `tools/audit/DeadCode` (and with a look at reflection, JSON members, scripts and interface implementations) before you remove it.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **The brain decides where, the attack system decides when.** `AiStateMachine` enters `Attack` when the target is in reach and in sight, leaves it when it is not, and does nothing else there. `WindupTicks`, `WindupRemainingTicks`, `AttackCooldownTicks`, `CooldownRemainingTicks` and `ExternalAttackControl` leave `AiBrainComponent`, `AiAttackReadyEvent` goes. A wind-up that is under way still holds the monster in `Attack`: ask the attack state for it, and keep the test that proves it.
- **A villager is a villager.** `SettlementNpcSpawner` makes only people. Its monster branches, the threat table and the aggro radius go; `NpcActorProfile` keeps no field that only those branches read.
- **One source of walls.** `WorldSimulation.WorldPhysics` stays, `ObstacleGrid` goes. `TileObstacleGrid` is a test double: it moves to `tests/shared`, where every engine test project finds it.
- **One ray.** `WorldSimulation.Raycast` stays and asks `WorldPhysics`. The other three and the type `WorldRaycastHit` go; a test double that used them asks the grid and the walls itself, in a few lines.
- **What only tests call** goes with its tests when the rule exists elsewhere in the product; move the assertion to the member the game calls when it was the only proof. A helper a test needs to build its scene moves to the tests. A read-only counter or flag that lets a test observe a rule stays. Item and skill ids that only tests name move into `tests/shared/TestGameplayKeys.cs` or its neighbour.
- **What stays:** members read by JSON, by scripts, by reflection or through an interface, and what `tools/` runs on purpose.
- **An empty chest with a time is a chest.** It is stored and read like a full one, in the format of prompt 157; no new number of the format when the bytes do not change.
- **The seed and the catalog say what a prop is**, the chunk says what is left of it. The mapper hands over only what the packet carries, and the state that is put over a prop keeps the maximum and the tier the prop has. Nothing is added to the packet.
- `SmartStructureBaker.Floors` uses `DeterministicMath.FloorDiv`; its own copy goes.
- The behaviour of the game does not change: the recorded run of prompt 159, if it is on master, and every test of a rule that stays pass unchanged.

## Tasks

1. The attack state: first a test that walks a monster from chase to strike through both systems and records state and ticks; then the removal; the record stays the same.
2. The world: `ObstacleGrid`, the rays, the move of `TileObstacleGrid`.
3. The villagers.
4. The two faults, each with its test, before the names.
5. The names of the scan, layer by layer. Put a table into the pull request: name, what became of it (gone, moved to tests, stays and why).
6. Documents that name something removed.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No forwarding member, no `[Obsolete]`, no compatibility with older worlds.
- Nothing allocated on the tick or in a frame; the allocation tests stay as they are.
- Zero warnings, no new package.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `grep -rnw "AiAttackReadyEvent\|ExternalAttackControl\|ObstacleGrid\|RaycastWorld\|RaycastEntities\|WorldRaycastHit" engine server desktop tools` finds nothing.
- [ ] `TileObstacleGrid` stands under `tests/`.
- [ ] A looted crypt chest waits its hours across a restart; a bush, a cactus, a dead tree and a rock of every tier have the same maximum and tier on both sides after a chunk arrived.
- [ ] The table of task 5 is in the pull request, and `tools/audit/DeadCode` run before and after shows the difference.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Unused members of `server/` beside the villagers and of `desktop/` (after the split of the world and of the windows), `BuildingGrid` and `WorldCollision` (a prompt of their own), any balance value.
