# 208 — A cavern pocket from layout, floor and hall sites

> **Type:** refactor
> **Scope:** engine
> **Depends on:** none, it can start now
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `engine/Carbon.Maps/Caverns/CavernTopologyCarver.cs`
> - `engine/Carbon.Maps/Caverns/CavernLayout.cs`
> - `engine/Carbon.Maps/Caverns/CavernFloor.cs`
> - `engine/Carbon.Maps/Caverns/GrandHallSites.cs`
> - `engine/Carbon.Maps/Caverns/CavernPocketPlan.cs`
> - `engine/Carbon.Maps/Caverns/CavernPropPopulator.cs`
> - `tests/engine/Carbon.Maps.Tests/**`

## Context

`engine/Carbon.Maps/Caverns/CavernTopologyCarver.cs` (677 lines) is one static class that makes a cavern pocket. It has four jobs: it draws chambers and tunnels from the seed, it carves them into a grid and smooths the walls, it joins what is cut off and makes the heights, and it chooses the places for great halls. `Carve` has 14 parameters, three of them results. Most of the others are arrays that belong to `CavernPocketPlan`, which has them filled here. A change of the smoothing therefore stands beside the choice of halls. No test holds the exact result: `CavernGenerationTests` checks rules (sites, connected chambers, minerals, halls, no allocation), and the golden fingerprints cover the overworld, the rivers and the villages. A change of every cave would pass.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `CavernFingerprintTests` come first. For several seeds and entrances they hold one number over every tile of the pocket (solid, height, variant, moisture), the great hall, the tiles of its boss and its chest, and the props.
- `CavernLayout` draws chambers and tunnels from the seed: `BuildChambers`, `BuildTunnels`, `CreateCurvedTunnel`, `PackEdge` and the small types they use.
- `CavernFloor` says which tiles can be walked and how high they are: `CarveChambersAndTunnels`, `SmoothWalls`, `EnsureConnectedFromCenter`, `BuildHeightLevels`, `TryFindWalkableNear`, `HasFloorMargin`. It rents its three arrays from the pool, clears them after renting and returns them in one `finally`. `CavernPropPopulator` asks it for `HasFloorMargin`.
- `GrandHallSites` chooses the places of the great hall, its boss and its chest (`TrySelectGrandHallSites`).
- `BuildTiles` moves into `CavernPocketPlan`, beside `TrySampleTile`, which reads the same packed numbers: 0x80 for solid, 0x03 for the height; the variant is `SpatialHash.Hash32(seed, wx, wy, 0xCA7E41)`. `CavernTopologyCarver` goes.
- The order of all draws stays: `DeterministicRandom(pocketSeed)`, the noise of the walls from `pocketSeed ^ 0x9E3779B97F4A7C15`, chambers, tunnels, carving, smoothing, joining, heights, halls, tiles.
- `GeneratorVersion` is not raised, because no tile changes. Filling a chunk from a plan that exists allocates nothing, as today.

## Tasks

1. Write `CavernFingerprintTests` and see them green on the old code. Break one constant to see them fail, then put it back.
2. `CavernLayout`, then `CavernFloor`, one commit each, with the fingerprints green after each.
3. `GrandHallSites` and the packing of tiles; delete `CavernTopologyCarver`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `CavernGenerationTests`, `GenerationPipelineTests`, `GenerationAllocationTests`, `MmorpgWorldGenV12Tests`. Written first: `CavernFingerprintTests`, which do not exist today.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: `CavePortalMaterializer`, `CavernCryptChestMaterializer`, the loot of crypt chests, `GeneratorVersion`, every number that changes a cave.
- Beside this prompt may run: Everything. grid-and-collision edits other files of the same folder. Prompt 181 owns `engine/**` for unused names; when its table names a member of this class, take its version.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
