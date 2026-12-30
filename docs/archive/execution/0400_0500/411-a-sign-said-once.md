# 411 — Describe a map sign in one place

> **Type:** refactor
> **Scope:** desktop/hud
> **Depends on:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Minimap/**`
> - `desktop/Carbon.Desktop.Hud/**`: only call sites a changed signature forces
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/execution/411-a-sign-said-once.md`
> - `docs/archive/execution/0400_0500/`

## Context

Inns, lighthouses, hot springs, wrecks and temples each added one map sign, and each had to edit about fourteen lists. Three of those branches conflicted with one another in all of them. The next sign should be one row, one glyph and its texts.

## Findings

- Verified: a sign is named in `MapLandmarkKind`, `MapLandmarkKinds.IsLasting`, `MapLandmarkMapper`, `MinimapIconKind`, `MapIconRank`, `MinimapIconCollector` (`AddSeenPlaces` and `SignOf`), `MinimapIconPainter`, `ActorGlyphs`, `LandmarkGlyphs`, `MapMarkKind`, `WorldMapMarkCollector.KindOf`, `WorldMapMarkPainter`, `WorldMapLandmarkNames` and `WorldMapLegend`, plus the two locale files.
- Verified: several lists end in a silent default. `SignOf` answers `Motherlode`, `KindOf` answers `CaveEntrance`, `WorldMapLandmarkNames.Key` answers the river village, and `MinimapIconPainter` draws a monster's dot. A forgotten line compiles and shows a wrong sign.
- Verified: `AddSeenPlaces` lists the lasting signs that `IsLasting` lists too, less those with a path of their own (villages, shrine, caves).
- Verified: a sign's glyph is chosen twice on the minimap, in `MinimapIconPainter` and again in `ActorGlyphs`.
- Verified: `WorldMapLegend` holds 24 keys and 24 glyph calls tied by number, and `WorldMapLayout.LegendRowCount` repeats the count by hand.

## Tasks

1. Before any change, write a test that paints every `MinimapIconKind` and every `MapMarkKind` and records what is drawn, and one that walks every `MapLandmarkKind` through mark, sign, rank, name and lasting. They pass on the old code and stay as they are.
2. Give each sign one description that holds what the lists repeat, and let the lists read it. A kind left out of it fails the build or a test that names the kind.
3. Choose a sign's glyph in one place for minimap and world map.
4. Build the legend from one list of rows; its length gives the row count.
5. State in the pull request which files the next sign touches.

## Constraints

- The plausible wrong result: signs drawn in another order or on another rank, a legend in another order, or a table that allocates or calls a delegate per sign and frame where none was before.
- Refactoring only: nothing a player sees or an operator reads changes, except where a task says so. No recorded hash, golden or picture is written again.
- By the owner's word: no version number rises, no other game is named, and locally only an incremental Release build, the tests named below and the architecture tests run. `tools/ci/verify.sh` is not run; CI does the rest.
- No abstraction beyond the tasks, no forwarding member under an old name, no guard or limit loosened.
- Prompts 409 (`server/`) and 410 (`desktop/Carbon.Desktop.Networking/`) run beside this one. Do not touch those directories.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker, not an ad-hoc change.

## Definition of done

- [ ] The two tests of task 1 pass before and after without a changed expectation.
- [ ] No list of signs has a default that draws or names another sign.
- [ ] A new sign needs its enum value, its description, its glyph and its texts; the pull request shows the list.
- [ ] `WindowAllocationTests` and the minimap allocation tests pass.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~Map|FullyQualifiedName~Landmark|FullyQualifiedName~Sign|FullyQualifiedName~Minimap|FullyQualifiedName~WindowAllocation"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- The look of any glyph; the engine's `PlaceKind` and `PointOfInterestKind`.
- Faults found on the way: list them in the pull request.
