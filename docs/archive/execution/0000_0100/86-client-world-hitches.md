# 86 — Remove the client's hitches while exploring and gathering

> **Type:** perf
> **Scope:** `desktop/hud`, `desktop/networking`
> **Depends on:** none; 83 deletes dead client code, 85 edits `engine/Carbon.Maps` and 87 edits start-up in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Minimap/**`
> - `desktop/Carbon.Desktop.Networking/World/**`, `desktop/Carbon.Desktop.Networking/Session/**`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop/Diagnostics/**`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/**`
> - `docs/performance.md`, `tools/screenshots/**`, `tests/desktop/**`

## Context

The average frame is measured in `docs/performance.md`; single slow frames are not. An audit read the code and found the ones below. Its times are estimates; measure first.

## Findings

- Verified: `MapMutationApplier.ApplyPropChanged` marks the chunk dirty on every hit on a tree or rock, so nearby terrain meshes, the minimap and the explored map are built again though none of them draws the durability.
- Suspected: `ExploredMapArchive` serializes every explored chunk on the frame thread every 8 seconds, about 15 KB of large-object memory per chunk (15 MB at 1,000 chunks), because its first buffer size leaves out most of the data and the stream doubles.
- Suspected: `ZoneWorldSession.FollowLocked` generates 9 chunks in one frame when the player crosses a chunk border (17 diagonally), and an imported chunk delta regenerates its chunk in the frame.
- Suspected: the frame allocates 7.7 to 11.5 KB in the day, water, village and abyss scenes and 1.5 KB at night and in rain. The source is unknown, apart from about 200 bytes in the `_telemetry.Update` lambda and the enumerators of `RemoteEntitySession`.

## Tasks

1. Measure each finding on `master`: worst frame and bytes. A finding that does not hold is reported and not "fixed".
2. A hit on a prop rebuilds no terrain mesh. The minimap and the explored map update only when what they draw of the prop changes, such as a felled tree.
3. Saving the explored map takes no visible time from a frame, however large the map: exact buffer size, reused, written from a snapshot on the worker. File format, interval and the save at exit stay.
4. Crossing a chunk border spreads new chunks over frames, nearest first. A chunk inside the view or the player's movement and collision reach is never missing, also after a teleport, on a fast mount and with the camera zoomed out.
5. Find where the 8 KB per frame come from with temporary probes, and remove what is ours. Report what belongs to a library.

## Constraints

- The picture and the world stay identical. Existing tests that assert the old dirty marking may change; name them in the PR.
- No new thread touches the chunk world.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR gives worst frame, p95 and bytes per frame before and after, for walking across borders, gathering and a map of 4,000 explored chunks.
- [ ] Tests: no mesh rebuild on a hit; an explored map saved and loaded is equal, also when it changes during the save; needed chunks exist after each kind of move.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- GPU work, the light map and draw calls.
- Files of the engine.
