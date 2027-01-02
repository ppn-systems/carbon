# 459 — The way further down

> **Type:** feat
> **Scope:** `engine/Carbon.Maps/Underworld`
> **Depends on:** 458 merged.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`
> - `engine/Carbon.Maps/**`, `engine/Carbon.Creatures/Spawning/**`
> - `server/Carbon.Application/World/**`, `server/Carbon.Handlers/World/**`, `server/Carbon.Runtime/**`
> - `app/Carbon.App/Gameplay/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App.Networking/**`, `app/Carbon.App.Rendering/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Hud/**`
> - `resources/config/worlds.json`, `resources/config/structures.json`, `resources/config/spawning.json`, `resources/config/props.json`
> - `resources/localization/**`, `resources/art/**`
> - `tools/screenshots/**`, `tools/worldgen-preview/**`, `tools/benchmarks/**`, `tools/ci/test-seconds.json`
> - `tests/**`
> - `docs/world/**`, `docs/technical/**`, `docs/README.md`, `docs/screenshots/459-the-way-further-down/**`

## Context

The first part of the underworld that can be played: go down a shaft in one mine, walk through a land under the ground, and come up in another ([ADR-227](../adr/ADR-227-a-world-under-the-mines.md) D1 to D7, D13).

## Findings

- Verified: `CavernPocketPlan.Build` knows floor, ways and every rival place once the caches are set, and before `CavernReservedSpots`. All open floor of a mine is joined, but a vein or a brazier may plug a narrow way, and `CavernSafeWays` lifts only traps.
- Verified: a mine stands in a cell of 320 by 320 tiles, ten chunks each way, and never reaches its border. About a third of the cells have none.
- Verified: a plan of a mine holds about 154 KB, and up to 384 are kept.
- Verified: `BiomeKind` ends at 15. A new value must have properties, art, a name in both languages, a mood and its particles, or start and tests fail. Masks of biomes have 32 bits.
- Verified: only `ShallowWater` and `DeepOcean` are water, with the depth in `Elevation`.
- Verified: `ArrivalGround` and the spawn margins protect the cave's landing and exit alone. `InteractionReach`, `Confinement` and `CavePortalMaterializer.RequireKinds` name their kinds.
- Verified: a cold cell is made on the tick unless something prepares it, and all worlds step one after another within 33.3 ms.
- Verified: `CaveEffects` draws at most 8 lights.

## Tasks

1. The shaft by D1, chosen by a hash stream of its own, so that nothing else in a mine moves. The chosen way to it is cleared of whatever blocks a walker. One resolver tells the shaft of a cell to the mine and to the underworld; it keeps a small record a cell, not the plan.
2. The underworld by D5 and D6. Each cell has a hub: its ascent, or a hashed point where there is no mine. Each border of two cells has one gate, hashed from the border. Curved ways join the hub to the four gates inside the cell. Noise shapes the rest: rock, terraces, lakes, lava (solid for now). Ground is a function of seed, tile and the small record of the cell. Round each ascent lie five tiles of level, dry, empty floor.
3. `RegionAt(tile)` names the region also where the tile is water, for whoever asks later.
4. `DeepShaft` (88) and `DeepAscent` (89): art, prompt, glow, and a light from above at the ascent. Going down and up fades as at the mine's ladder. Safe landings and no monsters near both. Someone who logs in beside either is where they left.
5. The four regions to look at: each with its own floor, rock, air, light, three props or more, and particles, so that one knows at a glance where one is. Plants and crystals glow; the budget of lights is set by measurement, nearest first, without popping. This is what the owner will see first: work on it in rounds.
6. Map, radar and legend show shaft and ascent once seen; the arrow at the rim points to the nearest ascent. The explored map of mine and underworld are two. The codex gains the four biomes, the underworld, the shaft and the ascent, each with a picture and two sentences.
7. Sound: the wind at the shaft, steps and ambience per region from what there is.
8. Background workers prepare the underworld ahead of walkers. Measure a cold cell and a warm chunk and give both in the PR.
9. Tests over many seeds and cells: every mine has one shaft; one can walk to it from the ladder on the real grid; its tile is that of the ascent; neighbours are joined at the same gate, and one walks from ascent to ascent over several cells; a chunk is the same in whatever order it is made; 0 bytes for a warm chunk; through a real server, down in one mine and up in another with the right place to return to, death below, and a login below; changes to the same tile in three worlds stay apart.

## Constraints

- No monsters below yet: say so in the spawn configuration, not by an empty table that looks like a fault.
- `CavernFingerprintTests` changes once, for the shaft; the surface's fingerprints stay.
- Tests that demand a share of the surface, ores or vegetation of every biome leave the four out by the question of 458, not by a list of names.
- No version is raised; the PR says that an old world must be made anew.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 9 pass, and those of reach and joining fail when the clearing or the gates are taken out.
- [ ] Screenshots of each region by itself and at a border, of a shaft in each kind of mine, an ascent, and the map in both languages. You have looked at them and improved each region at least twice.
- [ ] A frame in the brightest region is within the frame budget of the surface, held by a scene in `tools/screenshots/frame-budgets.json`.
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

- Monsters, ores, materials and the boss (460). Ruins, burning lava, music (461).
