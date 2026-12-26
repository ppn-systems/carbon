# 110 — Monsters spawn by a budget around players

> **Type:** feat
> **Scope:** `engine/creatures`, `engine/maps`, `server/world`, `config`
> **Depends on:** 108 (it edits the same class)
> **ADR:** [ADR-118](../adr/ADR-118-monster-spawning-by-budget.md), accepted
> **Declared paths:**
> - `engine/Carbon.Creatures/**`, `engine/Carbon.Maps/Building/**`, `engine/Carbon.AI/**`
> - `server/Carbon.Application/World/**`
> - `resources/config/spawning.json`, `resources/config/structures.json`, `examples/mods/crimson_relics/config/spawning.json`
> - `resources/localization/en.ini`, `resources/localization/vi.ini` (torch and lantern descriptions only)
> - `tests/engine/**`, `tests/server/**`, `tests/desktop/**`
> - `tools/benchmarks/**`, `tools/balance-sim/**`
> - `docs/monsters.md`, `docs/performance.md`, `docs/balance/README.md`, `docs/modding/README.md`, `docs/modding/README.vi.md`

## Context

`MonsterSpawnerSystem` keeps a cap per 768-unit cell. ADR-118 names its five weaknesses and replaces it with a budget per player. The owner wants no compatibility with the old way: delete it, its config fields and its tests.

- Verified: `MonsterSpawnerSystem` and `BossLairSystem` each read at most 64 anchors.
- Verified: `minSpawnDistanceFromAnchor` is 384 (12 tiles); the server sends entities within 768 units on each axis plus an exit margin of 64; the default zoom is 1.95.
- Verified: about ten Host tests set `BaseCellCap = 0` to get a world without wandering monsters.
- Verified: only `IsNearCampfire` stands for light; `BuildingGrid` keeps an index of campfires.
- Verified: quests name `wild_slime`, `skeleton_archer`, `thornback_boar` and `blood_bat`. Bounties draw from their own pool.

## Tasks

1. Budget (D1, D7). Start values: 40 by day, night and Blood Moon by their existing density multipliers, half a budget more per further player in the same area, three times at most; about 26 in caverns. The density a lone player meets by day stays within 25 % of today's; measure both and say so.
2. Place (D2). A monster appears between the edge of what the server sends to any player, exit margin included, and 1,792 units. On the first fill after a player enters a world, 384 units is enough. A pack stays together and obeys the same rule for each member.
3. Pace (D3). An empty area fills to half in about 10 s and slows from there. Killing without a pause from one spot yields no more kills an hour than today; a test compares both on a fixed clock. Caverns stay clearly slower than the surface.
4. Light (D4). An index of light-giving structures, by the pattern of the campfire index, with a radius per structure in `structures.json`: campfire 10 tiles, torches 8, lanterns 10, fireplace, chandelier and burning furnace 8. A furnace gives light only while it burns. `campfireSafeMarginTiles` and `IsNearCampfire` go where this replaces them; keep what other rules need.
5. Night (D5). `death_knight`, `orc_shaman` and `crimson_demon` get day weight 0 on the surface where the biome still has at least three other species for every level that has any by day; otherwise leave them. No area level that has monsters by day today may lose them all. At dawn night species leave unseen.
6. Leaving (D6). Beyond 2,400 units at once, between 1,280 and 2,400 at random with a mean of 30 s. Never while in view, fighting, damaged within the last 20 s, or exempt.
7. The tick allocates nothing in steady state, and nothing grows with the ground explored. With 200 spread players the spawner costs no more than today; give both numbers from `WorldTickBenchmarks`.
8. Remove the old fields, code and tests, and the text that describes them. Tests get one clear way to ask for a world without wandering monsters.
9. The descriptions of torch and lanterns say that monsters do not appear in their light, in both languages. `docs/monsters.md` describes the new rules.

## Constraints

- Rolls use the secret entropy (ADR-026) and the same key and history give the same spawns.
- No wire change. Boss lairs, event boss, treasure guards, tower, rift and battle monsters behave as before, apart from the limit of 64 players.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Tests prove, each failing without its change: the 65th player has monsters around them; ten players together meet more than one alone; no monster appears inside any player's view after the first fill; none appears in light, and one does when the torch is gone; night species leave at dawn but not in view; a fighting monster never vanishes; a player who walks 2,000 tiles leaves nothing behind in memory.
- [ ] An allocation test covers the scan with 100 players.
- [ ] The PR gives density, kills an hour and cost, before and after.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Spawner blocks, peaceful animals, monsters that burn in daylight.
