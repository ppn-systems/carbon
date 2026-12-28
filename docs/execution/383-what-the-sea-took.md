# 383 — What the sea took

> **Type:** feat
> **Scope:** generated deep-water places: shipwrecks and sunken temples
> **Depends on:** 382 merged
> **ADR:** 210, amends ADR-032 (D11) and ADR-094 (D3). The owner approved these decisions on 2026-12-28, so its status is Accepted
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

Boats and diving lead nowhere in particular. This puts wrecks and drowned temples in deep water, guarded, with a chest that fills again.

## Findings

- Verified: `GeneratedSiteStreamer` puts cave mouths, wild balloons and outposts into a world, on server and client alike. `OutpostResolver` (own cells, hashed candidates, `SiteCache`, public seed), `OutpostStreamer`, `OutpostMaterializer` and `OutpostLayouts` are the pattern to follow.
- Verified: ADR-205 rejected the village rules (`LandmarkRules`, `PointOfInterestKind`) for such places: whatever is a landmark counts as a safe village for spawning, the world boss, the war horn and treasure.
- Verified: `FlatPadJudge` refuses `BeachSand` and all water.
- Verified: `StructureOwners.World` and any faction owner make a piece one that players can use but not break, build over or take down.
- Verified: ADR-205 raised neither `GeneratorVersion` nor the delta format, and worlds saved before are not supported. The owner chose the same here.
- Verified: `tide_reaver` is a land monster of the beach without a `habitat`; it cannot guard deep water. `reef_siren` lives in Medium to Deep, `abyss_eel` in Deep to Abyss.
- Verified: oxygen drains only in Deep and Abyss (30 s, 1 or 1.5 a second).
- Verified: `OxygenService` counts a sailor as out of the water and refills 10 a second, so taking the boat in hand above a wreck fills the breath in three seconds.
- Verified: `CryptRefill` fills a chest when its warden dies and `cryptRefillHours` passed. `CryptBossLock` and `ChestAccess` keep it shut while the warden lives. `WorldChests.Fills` names chests nobody can put things into.
- Verified: outposts have garrison code of their own (ADR-205 D4). Share it where it fits.

## Decisions

- **D1, where.** Own cells from the public seed, wholly in Deep water of the open sea, never in a river or lake, clear of `AbyssLairs`.
- **D2, two kinds.** A wooden wreck lying on its side (hull, broken mast) and a drowned temple (columns, slabs), each in several layouts. World-owned. Swimmers and boats pass between the pieces and never get stuck.
- **D3, guards.** Three to five of `reef_siren` and `abyss_eel`, one of them a champion, raised when a player comes near and gone unseen when all are far. They count for no budget and pay like others of their rank.
- **D4, the chest.** `SeaChest` stays shut while a guard lives and then says so. It opens for anyone, first come. Two hours after it was filled the guards return, and their fall fills an empty chest again. A chest with something left is let alone.
- **D5, loot.** Table `sea_chest` by the stage of the ground: gold, materials, pearls, rough gems and a `treasure.json` chance of 0.15 for a map of that stage. The balance sim holds a chest to 20 minutes of hunting.
- **D6, breath.** On board above Deep or Abyss water breath comes back at 2 a second (`water.json`), at the old rate elsewhere. The sailor still loses none.
- **D7, seen.** Through the water from a boat as a dark shape, clearly when diving; bubbles rise there. Marked on the map once seen.
- **D8, reserved.** `StructureKind` 77 to 81.

## Constraints

- By the owner's word of 2026-12-28: no compatibility with earlier builds, saves, databases or configs, and no version number rises (`WireProtocol.Version`, `GeneratorVersion`, the chunk delta format, the schema version, a config's `version`). Write no reader, migration or fallback for old data. If a test demands a higher number, that is a blocker issue, not a reason to raise it.
- Name no other game anywhere: code, comments, documents, ADR, commits, PR, issues. The owner asked for this.
- Declared paths are wide because the feature crosses every layer. Touch only what the decisions need.
- Texts in `en.ini` and `vi.ini`, both natural to a player.
- Wrong result 1: a place on the shelf at Medium depth, where nobody needs breath.
- Wrong result 2: guards that chase to the surface and leave the chest free, or that are killed from the boat.
- Wrong result 3: a chest emptied by one who never fought, while the fighters still fight. Shut until all are dead.

## Definition of done

- [ ] ADR-210 and a document under `docs/world/` are written; `boats.md` tells the breath on board.
- [ ] Tests over several seeds: every place is in Deep water of the sea on all its tiles; count per area in the PR.
- [ ] Tests: shut, opened, emptied, not filled before two hours, filled after the guards fall again, the same after a restart.
- [ ] Tests for breath on board above each depth.
- [ ] A test or recorded run that a hero of the right stage can clear one with the breath there is, surfacing once or twice.
- [ ] Captures from the boat, diving and on Low.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A swimming kind of `tide_reaver`, fighting from boats, items for longer breath.
