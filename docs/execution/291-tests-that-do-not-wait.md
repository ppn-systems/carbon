# 291 — Tests that do not wait

> **Type:** test
> **Scope:** tests, engine, ci
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.Maps/Caverns/CaveEntranceResolver.cs`
> - `tests/engine/Carbon.Maps.Tests/CaveSearch*.cs` (new)
> - `tests/server/Carbon.Host.Tests/**` (the collections of the classes, their group definitions)
> - `tests/desktop/Carbon.Desktop.Tests/WeatherPictureTests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/HostCollection*.cs` (new)
> - `.github/workflows/ci.yml` (the two `filter:` lines of `test-host` and the comment above them)
> - `.claude/skills/testing-style/SKILL.md` (caller edit: at most the rule of D2)

## Context

The Host suite (2,563 tests) takes 16 to 25 minutes on four cores. Measured on `master` at `b7893b0e4`:

- CI run 51797102554: the step "Test server" took 706 s (`rest`) and 401 s (`listed`); "Test desktop" 409 s and the live clients 121 s. Other runs: desktop 311 and 340 s. PostgreSQL stores 200 s.
- The result files of CI run 51799383967: `rest` ran 247 s on four threads and then **579 s on one**; `listed` 222 s on four and then **399 s on one**. The one thread is the collection `PacketRegistry` (`DisableParallelization = true`), which holds 56 classes. Only the 12 among them that call `PacketRegistry.Configure`, and `StartupSharedInstanceTests` (the process's hub and pools), were seen to change anything of the process. `RiftWorldTests`, `SaveAtomicityTests`, `TowerWorldTests` and most others swap nothing. One class that does, `SingleplayerHostAuthTests` (it also configures `ObjectPoolManager` with a pool it disposes), is **not** in the group and swaps both while other tests send.
- Locally, four cores, one class at a time: `SaveAtomicityTests` 41 tests in 167 s, `RiftWorldTests` 49 in 143 s, CPU time about equal to wall time. The tests compute, they do not wait.
- What they compute: `new WorldDirectory(...)` over the shipped catalog takes 2.4 to 2.7 s, also the third time in one process. Of that the `caverns` world alone takes 2.3 to 2.7 s, the overworld about 0.2 s, the other four nothing. Every fixture with a directory pays it, some twice per test (a restart, a second server that reads the store). A server and a singleplayer host pay it at each start.
- Why, read in the code and not timed apart: `MonsterSpawnService.Register` reads the world's spawn, and the cavern's spawn is `CaveEntranceResolver.TryFindNearest(0, 0, 6)`. That search means to stop one ring after its first find, but `stopRing` starts at `limit` and `Math.Min(limit, Math.Max(stopRing, ring + 1))` is always `limit`: it resolves all 169 cells, each with biomes, villages and rivers. With 8 rings (289 cells) ask `AuthoritativeWorld.TryFindNearestCaveSite`, on a journey into the caverns that names no cave mouth and under the lock of all sessions, and the operator's search in `WorldLandmarkLocator`; the client's `QuestGuide` asks too.
- `Snow_FallsOnlyInTheTwoSnowBiomes` calls `World(...)` twice in each of its 180 frames: 360 worlds, each with a new generator and nine chunks, beside one search by `TileOf`.
- Not the cause: password hashing is already at 1,000 iterations (`TestPasswordCost`), a SQLite database with its schema takes 5 ms, the other shipped configs a few ms.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the cave search stops.** A cell's entrance lies at least `CellMargin` inside its cell, so a cell, and a ring, that cannot hold anything nearer than the best found is not resolved. The answer is **the same site as a search of every cell within the radius**, ties included, for every start point and radius; a search that finds nothing still looks at all of them. No new cache, and no other change of what a world holds. This is a fault outside the tests (every server start, and a stall for all sessions on such a journey), so it is repaired in `engine/`, not worked around in the fixtures.
- **D2, a class runs alone only for a reason.** The group keeps the classes that change state of the process (the packet registry, the hub, the pools) and its summary says so; the type keeps its name `PacketRegistryTestGroup`, which ADR-043 and the open branches use. `SingleplayerHostAuthTests` joins it, and every other class leaves it and runs beside the rest. A class that must stay for another reason (a real host process under a time limit) says the reason in a comment at its attribute. A class that fails only beside others goes back with the cause named, never with a retry or a longer limit. A guard in the architecture tests fails when a Host test file calls `PacketRegistry.Configure(`, `ObjectPoolManager.Configure(` or `ActivateAsync(` (which configures both, ADR-043) and is not in the group; it proves on a sample that it finds one.
- **D3, the snow test builds its worlds once.** `Snow_FallsOnlyInTheTwoSnowBiomes` took 48 s of CI. It builds its two worlds before the loop and passes them to all 180 frames, as the game does. Time `TileOf` apart: if a search takes more than 1 s, the file holds the tiles it needs as constants and asserts that the generator says that biome there; otherwise leave it.
- **D4, nothing is bought with coverage.** No test is removed, skipped, merged or given fewer cases, ticks or assertions; no limit of `Eventually` or of a CI job is raised. No world, directory, database or resolver is shared between tests, and no test depends on another having run.
- **D5, the shards are balanced again** from the seconds after D1 and D2, in the two lines that `CiCoverageTests` reads.

## Tasks

1. Before any change: run the Host and Desktop suites one after the other with `--logger trx`; write down wall time, test count, the 30 slowest classes and the time spent with one test running. Keep the files for the comparison.
2. Test first for D1, green on the old code: for a set of start points (the origin, cell corners, far and negative tiles) and radii 0 to 8, `TryFindNearest` gives the site that a plain loop over `GetCell` gives. Then a test that a search from the origin with radius 6 resolves only the cells that could matter (`HasCell`); it fails on the old code. Then D1. Note the time of a directory before and after. The full search also filled the cache the overworld and the caverns share; nothing prewarms the cells of the caverns, so give in the pull request what `GetCell` costs for a cell not yet resolved near the origin (largest of the 169). Do not add a prewarm.
3. D2: list, per class that leaves, what it touches of the process (static state, `InstanceManager`, the environment, the console, the culture, fixed file paths or ports). Run the Host suite three times in a row after it.
4. D3, then D5 from a last recorded run.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No production code changes for a test's sake except D1, which is a fault of its own. No interface, no forwarding member, no setting added for tests.
- Open branches change many Host test files: the edit of a collection attribute is one line, with one comment line where D2 asks for a reason, and nothing else in those files moves.
- Allocation budgets and their measuring stay as they are.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The two tests of task 2 are in the engine suite; the second fails when D1 is reverted.
- [ ] A shipped `WorldDirectory` is built in at most 0.8 s on the machine that took 2.4 s or more before (both figures in the pull request).
- [ ] The group of D2 holds only classes with a named reason, and the guard fails when one of the classes that call `PacketRegistry.Configure` loses the attribute (shown once).
- [ ] The Host suite passes three times in a row, each with the test count of task 1 and no skip (this prompt adds no test there).
- [ ] The Host suite's wall time is at most 55 % of task 1's on the same machine.
- [ ] On the pull request's CI the two "Test server" steps take at most 660 s together (1,107 s before), neither more than 360 s; the figures of "Test desktop" and the PostgreSQL job are given beside the old ones.
- [ ] If a time goal is missed, the pull request names the classes that hold the rest; no goal is met by breaking D4.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Real-time waits that are the subject of a test (request timeouts, reconnects, a slow or stopping host, the harness's own ten seconds), and the full sweeps such as `SmithStagePictureTests`.
- The Desktop serial collections `GameText` and `Live host`.
- Other costs of a world's construction, the site prewarm of the world boss, more runners or shards, the Debug and drawn-frame job. Faults you find: list them in the pull request, do not repair them.
