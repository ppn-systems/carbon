# 183 — The world as it is: a stack stays on the ground, a jump is no slide, stone roofs are not always white

> **Type:** fix
> **Scope:** `server`, `engine`, `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/World/Replication/**`
> - `engine/Carbon.Prediction/Remote/**`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/Roof*.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Terrain/FacadeRenderer.cs`
> - `desktop/Carbon.Desktop/Gameplay/Audio/**`
> - `desktop/Carbon.Desktop.Audio/WorldSoundDirector.cs`
> - `desktop/Carbon.Desktop.Audio/WorldSoundFrame.cs`
> - `desktop/Carbon.Desktop.Audio/DoorSounds.cs`
> - `desktop/Carbon.Desktop.Networking/World/MapMutationApplier.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Prediction.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`
> - `docs/audio.md`
> - `docs/art/**`
> - `docs/screenshots/the-world-as-it-is/**`

## Context

Readers of the last round found places where the client shows or plays something that is not so. All were found by reading master `ac83da2f`; the first two are the serious ones. Check each statement before you act on it, and write the failing test first. Where the code differs, keep the intent and say so in the pull request.

1. **A stack on the ground vanishes when its amount changes.** `AoiReplicator.QueueVisualRefresh` stages a despawn and a spawn of the same id. `OutboundTickBuffer.Dispatch` sends all spawns, then the hits, then all despawns. The client therefore replaces the stack and then removes it, while the server still counts it as known and sends it no more. It happens when two dropped stacks merge and when a full bag takes only a part (`GroundLootService`, both callers of `_onStackChanged`): the rest lies there and nobody near sees it until they leave and come back. The client needs no despawn, because `EntitySnapshotApplier.ApplySpawn` replaces an entity it knows and keeps its age.
2. **A figure that is set somewhere else slides there.** `SnapshotInterpolationBuffer.Sample` blends between any two snapshots. The leash of the world boss (`WorldBossService`, `transform.Position = _bossSpot`), a waystone inside one world, a recall, `/tp` and standing up after death move a figure in one tick; everybody else sees it fly across the screen within about 33 ms, over walls and water, with the legs running.
3. **Every stone house has snow on the roof.** `RoofRenderer.ResolveStyle` turns a stone wall into `RoofStyle.SnowSlate`. Smithies and ore exchanges have stone walls in every village, so white roofs stand in the meadow and in the swamp (`docs/screenshots/village-and-ledges/village_roof_near.jpg`, `village_swamp.jpg`), a player's stone house in the desert gets one too, and a wooden house in the tundra has none.
4. **Doors are heard that nobody moves.** `WorldSoundProbe` counts open doors within four tiles and `WorldSoundDirector` plays a sound when the number changes, at the hero's own place. Walking past an open door plays "open" and "close", and a door that is held open with the key is silent because `HoldOpen` is not counted.
5. **The furnace falls silent when its window closes**, though it burns on: the loop asks `session.Smelting.Active`, the window's state, and not the lit furnace that stands there.
6. **Repairing a wall bakes its chunk again on every step.** `MapMutationApplier` queues the meshes around a structure for every change that arrives. A repair sends the health of the structure many times (about 50 times for a stone wall, calculated), and nothing a mesh shows changes. `Picture`, in the same file, already says what the mesh shows.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **One spawn, no despawn.** A refresh stages the new spawn only, and only for observers that already know the entity: ask the tracker that decides who enters and leaves the view, so that nobody receives a figure the server will never take away again. Others get the new state with their first spawn. Name and summary say what it does. `Dispatch` keeps its order.
- **A jump is a jump.** Two snapshots that lie farther apart than any movement could cover in their time are not blended: the figure stands at the first until the time of the second and then at the second, without velocity in between. The rule is one small named type in `Carbon.Prediction` with one number for the speed and one for the least distance. The number is well above the fastest movement the shipped configs allow (running, the fastest mount, a dash, a charge, a push); a test reads those configs and fails when one of them comes near. A lost second of packets while somebody walks or rides stays a glide.
- **What a roof is made of and what lies on it are two things.** `SnowSlate` becomes `Slate`. Snow lies on the roof of any material when the ground in the middle of the house is `FrozenTundra` or `AlpinePeaks`, in the way the snow is drawn today, and nowhere else. The flat clay roof gets a thin layer along its rim. A stone house elsewhere has a dark slate roof that looks as finished as the red shingles: lit band, ridge, rows, joints. Look at it in the meadow, the swamp and the desert, by day and at night, and improve it until it is beautiful.
- **A door sounds when that door moves**, at the door's place. A class of its own keeps what the doors near the hero were in the last look (a fixed table, no allocation) and answers with the doors that changed. A door that comes into reach, leaves it, is built or is broken says nothing; the first look after entering a world says nothing. Held open counts as open.
- **The furnace is heard where it burns**: the loop follows the nearest lit furnace within the reach of the campfire loop, from the state of the tile, with the window open or closed. `FurnaceLit` leaves the frame if nothing else reads it.
- **A mesh is baked again only when its picture changes.** Compare `Picture` before and after; map, rooms and lights keep what they need. The event of a hit on a structure stays as it is.
- No wire change, no new sound file, no new setting.

## Tasks

1. For the first two points write the test that shows the fault, commit it with its fix, and put its failing output into the pull request. For the ground stack the test replays what the sink received, in the order it was sent, on a set of known ids: after a partial pickup and after a merge the stack is known to every observer that knew it before.
2. Then roofs, doors, furnace and repair, one commit each, the test first.
3. Captures of the roofs, before and after, from the same scenarios (`village_roof_near`, `village_swamp`, `village_snow`, `village_desert`, and a stone house by night), at High and Low. Look at them with the Read tool. At most 8 pairs as JPEG of 200 KB under `docs/screenshots/the-world-as-it-is/`.
4. `docs/audio.md` says where door and furnace are heard; `docs/art` says when a roof carries snow.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A rule stands in one place: no forwarding member, no fallback, no setting for an older version.
- No allocation per tick or per frame; add the probe where a loop is new.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- Other branches are open: prompts 146, 148 and 173 edit `RemoteEntitySession.cs`, prompt 157 `ActionSession.cs`. You need neither.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every fault has a test that failed before its fix; say how you saw it fail.
- [ ] An observer that never knew a stack receives nothing for it.
- [ ] A figure on the fastest mount with one second of lost packets still glides; the boss on its leash does not.
- [ ] Repairing a wall from 1 % to 100 % queues no mesh; opening a door, breaking and building one still do.
- [ ] The pull request lists what differs from this prompt and what was not run (nobody listened to the sounds).
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Fires, lamps, rain and the light of windows; falling trees, dying monsters and hits on props: prompts of their own follow.
- Warning marks that stay after their caster died, and what a rift shows when its last monster falls.
- The chunk mesh itself and how it is baked.
