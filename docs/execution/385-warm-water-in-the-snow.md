# 385 — Warm water in the snow

> **Type:** feat
> **Scope:** generated hot springs in tundra and peaks
> **Depends on:** 384 merged
> **ADR:** 212. The owner approved these decisions on 2026-12-28, so its status is Accepted
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `tests/**`
> - `tools/balance-sim/**`
> - `tools/screenshots/**`
> - `tools/worldgen-preview/**`
> - `tools/ci/test-seconds.json`
> - `docs/adr/**`
> - `docs/world/**`
> - `docs/gameplay/**`
> - `docs/technical/**`
> - `docs/balance/**`
> - `docs/art/**`
> - `docs/screenshots/**`
> - `docs/README.md`
> - `docs/archive/**`
> - `docs/execution/**`

## Context

A steaming pool in the snow is a place to rest before going on. The owner approved a rest and a stamina blessing.

## Findings

- Verified: `GeneratedSiteStreamer` puts cave mouths, wild balloons and outposts into a world, on server and client alike. `OutpostResolver` (own cells, hashed candidates, `SiteCache`, public seed), `OutpostStreamer`, `OutpostMaterializer` and `OutpostLayouts` are the pattern to follow.
- Verified: ADR-205 rejected the village rules (`LandmarkRules`, `PointOfInterestKind`) for such places: whatever is a landmark counts as a safe village for spawning, the world boss, the war horn and treasure.
- Verified: `FlatPadJudge` refuses `BeachSand` and all water.
- Verified: `StructureOwners.World` and any faction owner make a piece one that players can use but not break, build over or take down.
- Verified: ADR-205 raised neither `GeneratorVersion` nor the delta format, and worlds saved before are not supported. The owner chose the same here.
- Verified: the game has no cold of the land. `frostbite` (effect 14) comes from monsters and lasts 6 seconds, so curing it alone is worth nothing.
- Verified: `shrine_vigor` gives faster stamina (1.3 for 600 s) in exactly these lands; multipliers of effects multiply.
- Verified: `status_effects.json` has a `group` in which a new effect replaces the old one (`meal`).
- Verified: water is terrain. A real pool would change generation and raise `GeneratorVersion`.

## Decisions

- **D1, a built pool.** The pool is world-owned pieces on level dry ground that one can walk into, drawn as shallow warm water with a rim of cobbles and stone lanterns. No terrain changes. It is not water to fishing, boats or swimming.
- **D2, where.** Own cells from the public seed in tundra and peaks, clear of other places.
- **D3, the soak.** Standing in it for ten seconds without moving fills the need for rest, takes `frostbite` away and gives `thermal_ease` (effect 32): stamina comes back 1.2 times as fast for 900 seconds, kept through signing out. A ring or bar shows the ten seconds. A step or a hit starts them anew. It works for several at once and any number of times.
- **D4, no stacking.** `thermal_ease` and `shrine_vigor` replace each other, the later one stays. The text says so.
- **D5, the look.** Steam that drifts, warm light at night, ripples round a bather, who stands in it to the waist without the held item. Low and Reduce Motion keep a still pool.
- **D6, the map.** Marked once seen, in the legend, found by `/locate`. The lanterns' light keeps monsters from appearing, no more.
- **D7, reserved.** `StructureKind` 84 to 86.

## Constraints

- By the owner's word of 2026-12-28: no compatibility with earlier builds, saves, databases or configs, and no version number rises (`WireProtocol.Version`, `GeneratorVersion`, the chunk delta format, the schema version, a config's `version`). Write no reader, migration or fallback for old data. If a test demands a higher number, that is a blocker issue, not a reason to raise it.
- Name no other game anywhere: code, comments, documents, ADR, commits, PR, issues. The owner asked for this.
- Declared paths are wide because the feature crosses every layer. Touch only what the decisions need.
- Texts in `en.ini` and `vi.ini`, both natural to a player.
- Wrong result: water tiles written into the terrain or the chunk delta.
- The soak is judged on the server's tick without allocating.

## Definition of done

- [ ] ADR-212 and a document under `docs/world/` are written; `travel-and-shrines.md` and `survival-needs.md` mention it where it matters.
- [ ] Tests over several seeds: count per area in the PR, the pool reachable.
- [ ] Tests: ten seconds, a step, a hit, two bathers, rest filled, frostbite gone, the exchange with the shrine's blessing both ways, kept after signing in again.
- [ ] Captures by day, by night, with two bathers and on Low.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Cold as a need, health from the pool, springs in ashland.
