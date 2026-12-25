# 272 — The simulation core, in parts

> **Type:** refactor
> **Scope:** engine (callers in server, desktop, tools)
> **Depends on:** nothing
> **ADR:** none (ADR-044, ADR-078, ADR-094 and ADR-111 keep their rules)
> **Declared paths:**
> - `engine/Carbon.Simulation/**`
> - `engine/Carbon.Prediction/Reconciliation/PredictionReconciler.cs`
> - `tests/engine/Carbon.Simulation.Tests/**`, new files in `tests/engine/Carbon.Prediction.Tests/`
> - `tools/benchmarks/**`
> - `tests/architecture/Carbon.Architecture.Tests/CodeHygieneTests.cs` (the static type-id allowlist)
> - caller edits only: every file outside these that names a moved or removed member (engine systems, `server/**`, `desktop/**`, `tools/**`, `tests/**`)

## Context

This is the hottest code of the server: 30 ticks a second, meant for 200 players and 3,000 monsters.

- `World/WorldSimulation.cs` (636 lines) holds the tick order, spawn and despawn, network ids, dirty flags and velocity, and besides them: the event buffers of every type with their static type ids; the circle overlap query over entities with its two scratch paths and the nearest-first rule (HP-11); the previous-transform snapshot and the three `GetInterpolated*` reads, which only the client draws with; and `Raycast`, which only passes the call to `WorldPhysics`.
- `ECS/EntityRegistry.cs` (470 lines) holds entity slots and generations, the list of active entities, component pools, attachment stores, and fifteen typed accessors over five cached pools. `IComponentPool` and `IAttachmentStore` have the same two methods, and the registry keeps two type-id counters, two growing arrays and two loops in each of destroy and grow.
- `Spatial/SpatialHashGrid2D.cs` (466 lines) holds cell coordinates, cell membership with its bucket pool, the occupancy bitmap, the region query and `QueryAoiDiff` (about 100 lines). Only tests and a benchmark call `QueryAoiDiff`. Only they use the point overloads of `Insert` and `Update`; `Insert(bounds)` and `Update(bounds)` do the same thing.
- Nothing in production calls `WorldSimulation.ClearDirtyFlags(Entity)` or `SimulationCommandQueue.PendingCount`. `SimulationCommand.ClientTick` is written by `MoveInput` and never read from a command. `IsSlotAlive`, `ActiveCellCount`, `ComponentPool.Count` and `EntityRegistry.EntityCount` have no caller outside their own class except tests. `ActiveEntities` and `ActiveEntitiesSpan` are two views of one list.
- **One input rule, written twice**: `SimulationCommandQueue.ApplyMoveInput` and the replay loop of `PredictionReconciler` each decide that a collider with mask 0 neither jumps nor feels terrain, start the jump, apply the input and set afloat. If one changes alone, the client mispredicts.
- **Placing an entity, written three times**: transform, previous transform and grid bounds are set together by the teleport command and twice by `PredictionReconciler`.
- Which collider counts is spelled out at each use: `MovementSystem.Integrate` (blocks on the world), `EntityCollisionSystem` (pushes, is pushed, mutual layer and mask), `OverlapCircle` (layer mask, triggers). The "resolve a circle or a box against the world" branch stands in `Integrate` twice and in `EntityCollisionSystem.ResolveAgainstWorld`.
- Benchmarks are in `tools/benchmarks` (`WorldTickBenchmarks`, `MovementSystemBenchmarks`, both `SpatialHashGrid*`). None measures the overlap query alone, or spawn and despawn.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, what is not the world's leaves it**, each to a class of its own that callers reach through the world: the event buffers; the circle overlap over entities; the transform history (the snapshot each tick and the interpolated reads). `Raycast` is removed; its callers ask `WorldPhysics`, and a world without physics still hits nothing. `WorldSimulation` keeps the tick order, an entity's life with its network id, and the marking of what changed. No member stays on the world only to pass a call on to one of these parts; `EnqueueCommand` and the reads of network ids and dirty flags stay.
- **D2, storage is one thing**: one interface for what holds something per entity slot (pools and attachment stores), one type-id source, one array, one loop to destroy and one to grow. Which slots are alive, their generations and the dense list of active entities are a class of their own. The order in which slots are reused and the dense orders of the list and of every pool stay as they are.
- **D3, the typed accessors stay** (`GetTransform` and its like). They read cached pools; they are not forwards, and their callers are not touched.
- **D4, the grid**: `QueryAoiDiff` goes, with its helpers, tests and benchmark (ADR-061 names it as history and stays as it is). One method puts an entity's bounds into the grid; the other three overloads go. The occupancy bitmap is its own type. The order in which a query writes its results does not change, on either of its two paths.
- **D5, one input rule and one way to place.** What one move input does to a mover (jump, terrain, velocity, afloat) is one function in `Carbon.Simulation` that the command queue and the replay call. Placing an entity (transform, previous transform, grid bounds) is one method of the world; marking it dirty stays with the teleport.
- **D6, collider questions have one home**, beside the collider (`Collider2D`): does it block on the world, does it push or give way, does a layer mask see it, do two collide. What the fields answer alone is a read-only property; a question with an argument (a mask, a second collider) stands in the static `Collider2DMath`, because `EngineDesignTests` allows no methods on a component. The world resolve by shape stands once.
- **D7, the dead goes**: the members that the context lists as unused or used by tests only, and one of the two active-entity views (the span stays). A test that used one observes the same thing through what production uses. `ReleasedCount` stays: it is how ADR-044's reuse is proven.
- **D8, nothing a player sees changes, and it is not slower.** The same state after the same ticks, bit for bit. No allocation in the tick and no virtual or interface call in an inner loop that has none today. The median of each benchmark is at most 2 % above the base.

## Tasks

1. On the old code, a recorded run of at least 600 ticks with a fixed seed of its own: several hundred bodies (walls, triggers, mask 0, swimmers, dormant ones, large colliders over several cells), move inputs with jumps and boat speeds, teleports, despawns and spawns that reuse slots, one short burst of spawns past the registry's 4,096 slots so that it grows. Recorded are the bits of every transform, velocity, jump and collider mask (the visual height of a jump rounded, because `MathF.Sin` and `MathF.Pow` differ between platforms), the active and pool orders, the dirty flags, the events, and the results in order of grid regions (both paths) and overlaps with a small and a large buffer. In `Carbon.Prediction.Tests`, the same for a replay with a jump, mask 0 and a boat. Both pass before and after; only the calls in them may change.
2. On the old code, in one commit: benchmarks for the overlap query (`OverlapBenchmarks`) and for spawn and despawn (`EntityLifeBenchmarks`), with their rows in `tools/benchmarks/README.md`, and the existing ones moved to the bounds overloads. Run them on this commit; it is the base. Keep the tables.
3. D7 and D4. 4. D2. 5. D1, one class per commit, each deleting the old code and fixing its callers. 6. D5 and D6, each with table tests of the rule.
7. Run the benchmarks on base and branch on one machine, alternating, at least three runs each, with `--allStats`, and compare medians. A value over 2 % is found and fixed, not explained away. If the base against itself varies by more than 2 %, report the spread and say that the limit could not be judged for that row.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless type erasure needs it, no compatibility with what was.
- At most seven parameters per constructor.
- No allocation on the tick in steady state; queries keep their stack and pooled scratch.
- The simulation stays single-threaded on the tick; only the command queue takes calls from other threads.
- No change to packets, opcodes or stored data. Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue. Other work is changing many of the callers: there, change only the lines that name what moved.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type in `engine/Carbon.Simulation` has more than 350 lines.
- [ ] `git grep -nE "QueryAoiDiff|IAttachmentStore|PendingCount => _commandQueue|ActiveCellCount"` finds nothing outside `docs/`.
- [ ] `WorldSimulation` has no member for events, overlap, interpolation or ray casts beyond the property that gives the part.
- [ ] The input rule is called by the command queue and by the replay, and neither tests a mask for 0 itself.
- [ ] Both recorded runs of task 1 did not change.
- [ ] The allocation tests pass, and one covers a tick with bodies that collide.
- [ ] The pull request has the benchmark tables of base and branch with medians and the difference, types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker, apart from tests of removed members.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*WorldTick*' '*Movement*' '*SpatialHash*' '*Overlap*' '*EntityLife*' --allStats
tools/ci/verify.sh --merge-master
```

One `dotnet` command at a time.

## Out of scope

- The AABB collider shape: no production code makes one, but removing it reaches into physics, maps and the building grid. It behaves as today.
- New behaviour in `MovementSystem`, `JumpSystem` and `EntityCollisionSystem` beyond D5 and D6; the direct writes to `Transform2D.Position` in server services; the replication of dirty flags. Faults you find: list them in the pull request, do not repair them.
