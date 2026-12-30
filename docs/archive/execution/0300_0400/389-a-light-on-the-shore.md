# 389 — A light on the shore

> **Type:** feat
> **Scope:** generated coastal place: lighthouse, pier and angler
> **Depends on:** 388 merged
> **ADR:** 210. The owner approved these decisions on 2026-12-28, so its status is Accepted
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

No generated place stands on the coast. This adds a stone lighthouse with a wooden pier, mooring posts, fish barrels and an old angler who buys fish and sells bait.

## Findings

- Verified: `GeneratedSiteStreamer` puts cave mouths, wild balloons and outposts into a world, on server and client alike. `OutpostResolver` (own cells, hashed candidates, `SiteCache`, public seed), `OutpostStreamer`, `OutpostMaterializer` and `OutpostLayouts` are the pattern to follow.
- Verified: ADR-205 rejected the village rules (`LandmarkRules`, `PointOfInterestKind`) for such places: whatever is a landmark counts as a safe village for spawning, the world boss, the war horn and treasure.
- Verified: `FlatPadJudge` refuses `BeachSand` and all water.
- Verified: `StructureOwners.World` and any faction owner make a piece one that players can use but not break, build over or take down.
- Verified: ADR-205 raised neither `GeneratorVersion` nor the delta format, and worlds saved before are not supported. The owner chose the same here.
- Verified: `plank_deck` is an ordinary floor and does not hold anyone above water. Only a piece with `isBridge` (`wood_bridge`) does: `WorldWater` and `BridgeDecks` ask for it.
- Verified: ADR-032 puts Shallow water from about 4 to 14 tiles off the shore and Deep beyond about 40; a boat floats from Shallow; a cast reaches 6 tiles.
- Verified: `StructureLights` keeps monsters from appearing within `lightRadius`, so a great light would be a great safe zone.
- Verified: a trader profile has one `buyRatioPercent`; the provisioner pays 35 % for fish.
- Verified: `SettlementCast` and `VillagePopulation` place villagers from points of interest only. Such a place needs its own way to a trader.

## Decisions

- **D1, where.** Own cells from the public seed: a level pad of `BeachSand` at the sea, with a straight pier in one of four directions over water that reaches Shallow for its last four tiles. 8 to 14 tiles long. Clear of villages, balloons, cave mouths, outposts and the first spawn. A river bank is not a coast.
- **D2, pier.** Walked on like a bridge, looking like planks on posts. A boat can be boarded from its end.
- **D3, the light.** The tower turns a wide beam at night and in bad weather. It is a picture: monsters are kept away only within 8 tiles. Low quality draws a still glow; Reduce Flashes slows it.
- **D4, the map.** The place is marked once it has been seen, and is in the legend. `/locate` finds it.
- **D5, the angler.** NPC 217 `old_angler`, who cannot be harmed, with a trader profile `angler`. Pays 45 % of the list price for fish that live only in Deep or Abyss water and 35 % for other fish and water goods. Sells bait, rope, cloth, planks and the first two rods.
- **D6, gold.** The limit of fishing at 50 % of hunting holds with the angler's price. If 45 % breaks it, take the highest price that holds and say so.
- **D7, protection.** World-owned: nothing there is broken or built over.
- **D8, reserved.** `StructureKind` 72 to 76.

## Constraints

- By the owner's word of 2026-12-28: no compatibility with earlier builds, saves, databases or configs, and no version number rises (`WireProtocol.Version`, `GeneratorVersion`, the chunk delta format, the schema version, a config's `version`). Write no reader, migration or fallback for old data. If a test demands a higher number, that is a blocker issue, not a reason to raise it.
- Name no other game anywhere: code, comments, documents, ADR, commits, PR, issues. The owner asked for this.
- Declared paths are wide because the feature crosses every layer. Touch only what the decisions need.
- Texts in `en.ini` and `vi.ini`, both natural to a player.
- Wrong result 1: making `plank_deck` a bridge. It would change swamp villages and what players build.
- Wrong result 2: a pier that ends in water to the ankle, or crosses a river mouth onto other land.
- Server and client must build the same place from the seed; nothing of it is sent.

## Definition of done

- [ ] ADR-210, `docs/world/coast.md` and the index are written.
- [ ] Over several seeds a test finds such places on the coast, with their count per area in the PR, each with a walkable pier from the pad to its end and Shallow water there.
- [ ] Tests: no overlap with other places; same answer in any order of loading; a boat boards at the end; the angler trades at the two prices and is there again after unloading.
- [ ] Preview images of the map with the places marked; captures by day, by night, in rain, on Low.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Quests of the angler, shops for boats, guiding light beyond the screen.
