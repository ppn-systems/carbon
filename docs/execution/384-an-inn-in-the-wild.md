# 384 — An inn in the wild

> **Type:** feat
> **Scope:** generated wayfarer inns in lands without villages
> **Depends on:** 383 and 379 (PR 868) merged
> **ADR:** 211. The owner approved these decisions on 2026-12-28, so its status is Accepted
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

Volcanic ashland and alpine peaks have no villages, and parts of the red mesa lie far from one. A lone inn gives a roof, a bed, warm soup and a board that points the way.

## Findings

- Verified: `GeneratedSiteStreamer` puts cave mouths, wild balloons and outposts into a world, on server and client alike. `OutpostResolver` (own cells, hashed candidates, `SiteCache`, public seed), `OutpostStreamer`, `OutpostMaterializer` and `OutpostLayouts` are the pattern to follow.
- Verified: ADR-205 rejected the village rules (`LandmarkRules`, `PointOfInterestKind`) for such places: whatever is a landmark counts as a safe village for spawning, the world boss, the war horn and treasure.
- Verified: `FlatPadJudge` refuses `BeachSand` and all water.
- Verified: `StructureOwners.World` and any faction owner make a piece one that players can use but not break, build over or take down.
- Verified: ADR-205 raised neither `GeneratorVersion` nor the delta format, and worlds saved before are not supported. The owner chose the same here.
- Verified: `LandmarkRules` has no village for `VolcanicAshland` and `AlpinePeaks`; `RedMesa` shares the desert village.
- Verified: lightning and rain act outdoors only, and a roof makes a tile indoors.
- Verified: `PlayerRest` calls `home.ClaimLocked` when somebody lies down in a bed, and the home recall scroll goes to the bed claimed. Check what it does for a bed no player owns.
- Verified: a dedicated server skips no night (ADR-200, ADR-203).
- Verified: villages get their names on the client, and one nobody has seen has no name (ADR-152).

## Decisions

- **D1, where.** Own cells from the public seed in ashland, peaks and mesa, on a level pad with ways out, at least 250 tiles from any village and clear of other places. Never above ground that falls away on all sides.
- **D2, the house.** One wood and stone house with a door, two or three beds, a stove or pot, table and benches, and a fire outside that never goes out. World-owned; doors open for all.
- **D3, beds.** Free, one sleeper each, resting as in a bed under a roof. They never become one's home, and lying down says nothing false about it.
- **D4, the innkeeper.** NPC 218 `innkeeper`, who cannot be harmed, with a profile `innkeeper`: soups and stews, bread, torches. Buys nothing.
- **D5, the board.** Used, it says for the nearest village and the nearest cave mouth the compass direction and a distance rounded to 50 tiles. The village's name only when the player has seen it, else "a village". It marks nothing on the map. The client works it out from the seed; nothing is sent.
- **D6, safety.** The fire's light keeps monsters from appearing. Those that chase come in: an inn is no refuge from a fight.
- **D7, the map.** Marked once seen, in the legend, found by `/locate`.
- **D8, reserved.** `StructureKind` 82 and 83.

## Constraints

- By the owner's word of 2026-12-28: no compatibility with earlier builds, saves, databases or configs, and no version number rises (`WireProtocol.Version`, `GeneratorVersion`, the chunk delta format, the schema version, a config's `version`). Write no reader, migration or fallback for old data. If a test demands a higher number, that is a blocker issue, not a reason to raise it.
- Name no other game anywhere: code, comments, documents, ADR, commits, PR, issues. The owner asked for this.
- Declared paths are wide because the feature crosses every layer. Touch only what the decisions need.
- Texts in `en.ini` and `vi.ini`, both natural to a player.
- Wrong result 1: an inn that counts as a village: a guard, a name, treasure and the war horn would follow.
- Wrong result 2: a search for the nearest village that stalls a frame. It may cover many cells: do it off the frame and keep the answer.

## Definition of done

- [ ] ADR-211 and a document under `docs/world/` are written.
- [ ] Tests over several seeds: count per area of each land in the PR, the least distance to villages, a way in from outside, every bed reachable.
- [ ] Tests: sleeping there leaves the home bed as it was; the recall scroll still goes to the old one; lightning does not strike inside.
- [ ] Tests for the board: right direction and rounding, name hidden and shown, nothing in reach.
- [ ] Captures of the inn in each land by day and by night, and of the board in both languages.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Paying for a room, quests, inns in other lands, skipping the night on a dedicated server.
