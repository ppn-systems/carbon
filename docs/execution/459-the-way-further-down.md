# 459 — The way further down

> **Type:** feat
> **Scope:** `engine/Carbon.Maps/Underworld`
> **Depends on:** tasks 1 to 3, as plain functions with tests, start beside 458; the rest follows once 458 is merged and `master` is merged here. The art of task 4 and the ground of task 5 come from 464.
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

## Tasks

1. The shaft by D1, chosen by a hash stream of its own, so that nothing else in a mine moves. The chosen way to it is cleared of whatever blocks a walker. One resolver tells the shaft of a cell to the mine and to the underworld; it keeps a small record a cell, not the plan.
2. The underworld by D5 and D6. Each cell has a hub: its ascent, or a hashed point where there is no mine. Each border of two cells has one gate, hashed from the border. Curved ways join the hub to the four gates inside the cell. Noise shapes the rest: rock, terraces, lakes, lava (solid for now). Lakes one can swim in lie in every region but the Sea of Fire, the largest on the Sunless Shore; lava fills the lakes of the Sea of Fire and a few small pools elsewhere. What stands on the ground is mostly stone; plants are sparse but in the Glowcap Forest. Ground is a function of seed, tile and the small record of the cell. Round each ascent lie five tiles of level, dry, empty floor.
3. `RegionAt(tile)` names the region also where the tile is water, for whoever asks later.
4. `DeepShaft` (88) and `DeepAscent` (89): the art of 464, prompt, glow, and a light from above at the ascent. Going down and up fades as at the mine's ladder. The ground around both landings is closed to building as at the mine's ladder (`ArrivalGround`), in the mine beside the ladder's own, and no monster comes near either. The prompt of the shaft says in words that what lives below is far stronger than what lives here. Someone who logs in beside either is where they left.
5. Each region has its floor, rock, name in both languages, mood and place in the codex's list of biomes, with the ground art of 464 and, for the rest, made plainly from what there is: enough to tell them apart. 460 gives them their look.
6. Shaft and ascent are marked on map and radar once seen, and the arrow at the rim points to the nearest ascent. The explored maps of mine and underworld are two.
7. Background workers prepare the underworld ahead of walkers. Measure a cold cell and a warm chunk and give both in the PR.
8. Tests over many seeds and cells: every mine has one shaft; one can walk to it from the ladder on the real grid; its tile is that of the ascent; neighbours are joined at the same gate, and one walks from ascent to ascent over several cells; a chunk is the same in whatever order it is made; 0 bytes for a warm chunk; through a real server, down in one mine and up in another with the right place to return to, death below, and a login below; changes to the same tile in three worlds stay apart; a wall or a trap beside the shaft or the ascent is refused.

## Constraints

- No monsters below yet: say so in the spawn configuration, not by an empty table that looks like a fault.
- `CavernFingerprintTests` changes once, for the shaft; the surface's fingerprints stay.
- Tests that demand a share of the surface, ores or vegetation of every biome leave the four out by the question of 458, not by a list of names.
- No version is raised; the PR says that an old world must be made anew.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 8 pass, and those of reach and joining fail when the clearing or the gates are taken out.
- [ ] `TickTimingReport` has a case of 200 players, half spread over the surface and half walking in the underworld, both worlds stepped in one tick. With `CARBON_TICK_TIMING=1` its p99 is under 33.3 ms; if `master` already misses that with the same players on the surface, it is no worse than there.
- [ ] A test shows that a walker at full speed causes no cold cell on the tick.
- [ ] Screenshots of a shaft in each kind of mine, of an ascent and of each region. You have looked at them.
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

- The look, light and sound of the regions and their codex pages (460). Monsters, ores and the boss (461). Ruins, burning lava, music (462).
