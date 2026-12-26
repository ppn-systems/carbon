# 303 — A wall is a wall

> **Type:** refactor (pull request 1), fix (pull request 2)
> **Scope:** engine, server, tools
> **Depends on:** none, but pull request 1 not at the same time as part 1 of 302, and pull request 2 not at the same time as part 2 of 302. Replaces pull request 2 of 197, which was never started; do not run that one any more.
> **ADR:** ADR-144 (what stops a body and what hides a target), written with pull request 2, Accepted by delegation of the owner; it amends D14 of ADR-032 and the sentence on deep water in D4 of ADR-139
> **Declared paths:**
> - `engine/Carbon.Maps/Streaming/*Collision*.cs`, new files for the parts beside them
> - `engine/Carbon.Maps/Streaming/ChunkWorld2D.cs` (its collision members only), `engine/Carbon.Maps/Streaming/SpawnLocator.cs`, `engine/Carbon.Maps/Data/MapTile.cs`
> - `engine/Carbon.Maps/Building/BuildingGrid.cs` (the two collision methods only)
> - `engine/Carbon.Physics/**`, `engine/Carbon.Simulation/ECS/**`, `engine/Carbon.Simulation/World/**` (colliders and their callers)
> - `engine/Carbon.AI/Steering/**`, `engine/Carbon.AI/Navigation/WaterSight.cs`, `engine/Carbon.AI/States/ChaseState.cs`, `engine/Carbon.AI/Systems/AiTargetSelector.cs`
> - `engine/Carbon.Creatures/Spawning/ChunkWorldSpawnSurface.cs`, `engine/Carbon.Creatures/Spawning/LandBossLairSource.cs`
> - `server/Carbon.Application/World/Combat/**`, `server/Carbon.Application/World/Projectiles/**`
> - `server/Carbon.Application/World/Construction/TileReach.cs`, `server/Carbon.Application/World/Fishing/CastTarget.cs`, `server/Carbon.Application/World/Actors/VillagerPlacer.cs`, `server/Carbon.Application/World/Monsters/MonsterSpawnService.cs`
> - caller edits only: the files in `server/` that make a `Collider2D`, `server/Carbon.Application/World/Actions/PlayerActionService.cs` (the dash and the two shots), `server/Carbon.Application/World/AuthoritativeWorld.cs` (constructor arguments)
> - `tools/benchmarks/**`, `tests/engine/**`, `tests/server/Carbon.Host.Tests/**`, `tests/shared/**`
> - `docs/adr/ADR-144-*.md`, `docs/adr/ADR-032-*.md` and `docs/adr/ADR-139-*.md` (the pointer), `docs/monster-ai.md`, `docs/fishing.md`, `docs/performance.md`

## Context

`WorldCollision` (856 lines) moves a circle out of the world, does the same for a box, and casts a ray. In it, or around it:

- **The push of a circle out of a shape stands six times**: tile, trunk, cut corner, south band and lip in `WorldCollision`, and the wall in `BuildingGrid.ResolveCollision`. They differ only in the direction taken when the centre lies on or in the shape. The walk over the trunks near a place stands three times.
- **A path for boxes that no program uses.** Every collider made in `server/`, `engine/` and `tools/` is a circle. `ResolveAabb` keeps a second copy of the ground rule, older than the first: it knows no mask, no water and no cut corner.
- **Three ways to ask for the same push**: with a mask, without one, with `canSwim`; and `ResolveEntityCollision` beside `ResolveCircleCollision`.
- **"Dry ground" is written out by those who place somebody**: `VillagerPlacer`, `ChunkWorldSpawnSurface`, `LandBossLairSource`, and `SpawnLocator` twice.

The ray is worse than its lines. It answers one question, "would a walker be stopped here", and is asked two: can this body go there, and does anything hide that target. To a walker deep water is a wall. So `WaterSight`, `TileReach`, `CastTarget`, `MonsterAttackEffects` and `AiSight` each go around the ray in a way of their own, and who has no way around has a fault. Followed through the code on master 72d1d0545:

- **Nobody can fight back in deep water.** `CombatService.HasLineOfSight` casts the ray. From a deep tile it hits at distance 0; towards one it hits at the shore. A hero's blow or skill on a target more than 6 units away is left out, and an arrow or bolt dies on its first tick over deep water. The monsters of the deep strike the hero through `WaterSight`. The leviathan of ADR-032 has loot nobody can earn with a weapon.
- **The same on a bridge over deep water.** The ray asks the tile and not the deck on it, while the movement asks both.
- **A dash from deep water goes nowhere** (`ComputeDashLanding`), though the mana and the cooldown are spent.
- **A shot through a closed corner.** A hero's shot is born 10 units from his centre and swept from there. The body has a radius of 7, so against two walls that meet at their corners, or below a cliff, the shot can be born behind the wall.
- **A ray can end without an answer.** When the walk over the tiles enters a blocked tile and the exact test of its box misses by rounding, the walk stops and the ray reports a clear line, whatever stands behind.
- **`WaterSight` samples a point each half tile** and can step over the corner of a wall. `HasWaterClearance` is a second copy of that loop.
- **A summoned monster can stand behind a wall.** It is put 46 units from its caller, a tile and a half; only the tile it lands on is asked.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

**Delivery.** Two pull requests in a row, each the work of one session on one branch. The first message of your session names your part; without one, do the first that is not on master yet. The coordinator starts the second when the first is merged.

Pull request 1, nothing changes, to the last bit:

- **D1, one class per thing that stands in the way.** Ground (solid tiles, water, steps), cliffs (cut corners, lips, the height of the surface), trunks (one walk over those near a place, margin 48) and buildings, which leave `BuildingGrid` (302 may have put them beside `WorldCollision` already; then start from there); and the ray. `WorldCollision` keeps the order: ground, cliffs, trunks, buildings, the length of the normal. The order of the loops, the position that changes in place between two shapes, and the double answer to a wall (as a closed tile and as a building) stay: the client predicts with this code.
- **D2, one push.** One method in `engine/Carbon.Physics/Separation` pushes a circle away from the nearest point of a shape; the caller gives the direction for a centre that has none. Each caller keeps the one it has today. Only the building takes the nearest face.
- **D3, one way to ask.** `ResolveCircleCollision` with the terrain mask is all there is. The forms without a mask and with `canSwim`, `ResolveEntityCollision` and the default body of the form with the mask in `IWorldPhysics2D` go.
- **D4, the boxes go**: `ColliderKind.Aabb`, `Collider2D.Box`, `ResolveAabbCollision` everywhere, the box branches of the movement, the separation and the overlap query (`EntityOverlaps`), and the methods of `EntitySeparation` and `CollisionDetector` that only they call. `Aabb2D` stays. A test whose subject is a box collider goes with it; one that uses a box to show another rule changes to a circle.
- **D5, dry ground is said by the tile**: not solid and not water, once, asked by the five places above. What each asks besides (props, buildings, height, biome) stays with it.

Pull request 2, two questions with two answers (ADR-144):

- **D6, one walk over the tiles, two rules.** `IWorldPhysics2D.Raycast` becomes two members. **Sight**: rock and the void, a step in height, a solid prop, a building; water never, nor a tile that carries a deck, and beside a deck a step counts as little as it does for the movement. **The way of a body**, with its terrain mask: what stops that body when it moves; a deck is ground to all but a water creature, which swims beneath it as today. The walk stands once and takes the rule in a form that costs no allocation and no virtual call per tile.
- **D7, who strikes needs sight, who walks needs a way.** Sight: blows, skills, the point of a ground skill, shots, bouts, taming, fetching, a pickup, a cast of the rod, a monster's blow and its decision to attack. The way, with the mask: the dash (a hero can swim, so a dash from the shore may end in or cross deep water), the steering and clearance of monsters on land and in water. The short rule "always within 6, and stop 4 before the end" moves to the engine beside the ray, once.
- **D8, the ways around go**: `WaterSight`, `HasWaterClearance`, the water branch of `TileReach.HasClearLine`, the two grids of `MonsterAttackEffects`, the stepping of `CastTarget`. A cast is judged by sight alone, so a tree on an islet now hides the water behind it.
- **D9, a land monster starts no fight across deep water by itself**, as today: whom it picks unprovoked it must have a straight way to. One that was struck answers: a shooter from the shore, a brawler by the ways to give up that exist.
- **D10, a shot begins at its shooter.** The line from the shooter to where the shot is born is tested by sight, like every later piece of its flight; a shot that is stopped there ends in its first tick. What it can hit and where it is drawn stay.
- **D11, a blocked tile always ends the ray with a hit.** Where the exact test misses by rounding, the distance at which the walk entered the tile is the answer.
- **D12, a summoned monster stands where its caller has a way to**, with the mask of the summoned; else at the caller's place or not at all, as today.

## Tasks

1. Pull request 1, on the old code first: a recorded run over the open world (two seeds), a cavern pocket, Skyhaven and a village with walls, open and closed doors and bridges. From a fixed seed: walks of many steps through `MovementSystem.StepSingle`, single pushes and rays, for the masks of a walker, a swimmer, one in the air, and a water monster; radii 4, 7 and 20. Positions, normals and distances are compared bit by bit. It must pass before and after. Beside it a test that a push and a ray allocate 0 bytes.
2. Run `*WorldCollision*`, `*MovementSystem*` and `*WorldTick*` of `tools/benchmarks` and keep the tables. Add a push beside walls and a ray through a village, which `WorldCollisionBenchmarks` does not have.
3. D4 and D3, then D2 and D1 part by part, then D5; each its own commit that deletes the old code. The benchmarks again.
4. Pull request 2, tests first, red on the old code, on real worlds: a hero in deep water strikes and shoots a water monster; from the shore; from a bridge over deep water; not through a wall in the water; a dash from deep water, and one that ends before a wall; a shot against two walls that meet at a corner, and up a cliff from its foot; a ray whose blocked tile the box test misses; a summon beside a closed house; a shooter on land struck by a swimmer shoots back, one not struck stays calm.
5. D6 and D11, then the callers (D7 to D10, D12), ADR-144, and a sentence each in `docs/monster-ai.md` and `docs/fishing.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. A type you add has at most seven constructor parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation. The members of `ChunkWorld2D` that implement `IWorldPhysics2D` stay members; its split is not asked for here.
- 0 bytes on every path of a push and a ray. No benchmark of task 2 slower than before by more than its own noise; show both tables.
- No packet, stored form, `GeneratorVersion`, damage, range or speed changes.
- In pull request 2 a recorded fight may change only where one of D7 to D12 says so; name the rule for each number you replace.
- Zero warnings, no suppression, no new package or project.
- Other branches change `GroundLoot*`, `Pets/**` and `PlayerActionService`; they keep calling `TileReach.HasClearLine` and `CombatService.HasLineOfSight`, so keep those two names.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

Pull request 1:

- [ ] The recorded run and the 0 byte test are green on the old code and on the new, with the same numbers.
- [ ] No type that `WorldCollision` was divided into has more than 250 lines, and `BuildingGrid` moves nobody.
- [ ] `git grep -nE "ResolveAabb|ColliderKind.Aabb|ResolveEntityCollision|canSwim" -- engine server tools tests` finds nothing.
- [ ] The benchmark tables before and after are in the pull request.

Pull request 2:

- [ ] Each test of task 4 was red on the old code, except those that pin what stays; the pull request lists both.
- [ ] `git grep -nE "WaterSight|HasWaterClearance" -- engine server tests` finds nothing, and no class outside the engine walks over tiles to judge sight for a blow, a shot, a pickup or a cast.
- [ ] ADR-144 is accepted and the two documents say what the game does.

Both:

- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*WorldCollision*' '*MovementSystem*' '*WorldTick*'
tools/ci/verify.sh --merge-master
```

## Out of scope

- `ChunkWorld2D` beyond its collision members, `TileWalkabilityGrid` and the path search, `StationReach` (its walls and doors are the rule of a room, not of sight), where loot falls, how far a monster sees, the strength of the monsters of the deep. Faults you find: list them in the pull request, do not repair them.
