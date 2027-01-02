# 458 — Ground for a second depth

> **Type:** refactor
> **Scope:** `engine/Carbon.Maps`
> **Depends on:** ADR-227, accepted. 452 works in `app/Carbon.App.Hud/Codex/**` at the same time: change that folder last, once 452 is merged and `master` is merged here.
> **Declared paths:**
> - `engine/Carbon.Maps/**`, `engine/Carbon.Creatures/Spawning/**`, `engine/Carbon.Creatures/Bounties/**`
> - `server/Carbon.Application/World/**`
> - `app/Carbon.App.Networking/World/**`, `app/Carbon.App.Networking/Player/Activities/QuestGuide.cs`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`
> - `app/Carbon.App.Hud/Minimap/**`, `app/Carbon.App.Hud/Codex/**`
> - `tools/benchmarks/**`
> - `tests/**`, `docs/world/**`, `docs/technical/**`

## Context

[ADR-227](../adr/ADR-227-a-world-under-the-mines.md) puts a second world under the mines. Much of the code takes "under the ground" and "in a mine" for the same thing. This prompt parts the two and changes nothing a player sees.

## Findings

- Verified: `WorldTransfers` refuses a journey between two worlds neither of which is the surface, and checks nearness and a cave site of the source, but never that the site leads to the world asked for.
- Verified: `TransferRecords` writes the source world as the place to return to on entering any `Dungeon`.
- Verified: `WorldGeneratorFactory` turns an unknown generator kind into the surface without a word. `WorldTemplateCatalog` checks the seed of a cavern only, neither frequency nor tile size, although `CaveEntranceBook` looks caves up by all three.
- Verified: `IWorldGenerator.CavePortalKind` allows one kind of passage a world.
- Verified: background work casts to `ProceduralWorldGenerator` (`ChunkStreamer`, `CellsAhead`, `ChunkWorld2D`).
- Verified: `ZoneGenerators` gives the mines no caves, so the client builds a second surface generator at every entry.
- Verified: `Biome == BiomeKind.Cavern` is asked in about ten places of the app for "under the ground", and `CaveEntranceResolver`, `FlatPadJudge` and `MineCompiler` each repeat a list of biomes that are no open land. `BiomePropTables` and `LandSurvey` size arrays by `Cavern + 1`.

## Tasks

1. One answer in the engine to "is this land under the ground" and one to "is this open surface land", asked by all the places above. Arrays by biome are sized by the enum. A switch that gives each biome its own look or sound keeps its cases; only the question "under the ground or not" moves.
2. A trait of a world, `IsUnderground`, for what holds for the mines and for what lies below them. `IsCavern` stays where a mine alone is meant. Name each place you moved in the PR.
3. Passages (ADR-227 D3): a world lists them; the server checks tile, nearness and target in one place. The return place follows D4.
4. A small interface for generators that prepare ground ahead, in place of the casts.
5. The client gives the mines the caves of the surface generator it keeps.
6. An unknown generator kind is an error at start, and so are worlds that share a seed but not frequency and tile size.
7. Tests: a request made by hand from the surface with a wrong target, a wrong tile or from too far is refused; return places for every journey there is today; every world of `worlds.json` names a known generator.

## Constraints

- No change to ground, structures, pictures, `resources/` or the wire.
- Warm chunks allocate nothing.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The fingerprints of ground, caverns and structures are unchanged, and no recorded value was renewed.
- [ ] `git grep -n "is ProceduralWorldGenerator\|as ProceduralWorldGenerator" -- engine server app` finds nothing, or the PR gives the reason for each line left.
- [ ] Entering a mine on the client builds no second surface generator; a test holds it.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The shaft, the underworld and every new biome (459).
