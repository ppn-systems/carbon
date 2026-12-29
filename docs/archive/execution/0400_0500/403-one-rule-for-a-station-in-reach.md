# 403 — Say once which station a hand reaches, and let the client find the smith again

> **Type:** fix, refactor
> **Scope:** `engine/economy`, `server/world`, `desktop`
> **Depends on:** none; 404 runs in parallel and may also edit `SessionHero` and `MultiplayerSession`
> **Declared paths:**
> - `engine/Carbon.Economy/Vendor/`
> - `engine/Carbon.Maps/Building/`
> - `server/Carbon.Application/World/Inventory/`
> - `server/Carbon.Application/World/Hosting/Composition/CharacterParts.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/`
> - `desktop/Carbon.Desktop.Networking/World/StationSession.cs`
> - `desktop/Carbon.Desktop.Networking/Session/`
> - `desktop/Carbon.Desktop.Networking/*.csproj`
> - `tests/engine/Carbon.Economy.Tests/`
> - `tests/server/Carbon.Host.Tests/`
> - `tests/desktop/Carbon.Desktop.Tests/`
> - `docs/execution/403-one-rule-for-a-station-in-reach.md`
> - `docs/archive/execution/0400_0500/`

## Context

The recipe list says that a recipe of the smith or the shrine keeper is out of reach unless the player stands almost on top of them, while the server would craft it from 175 pixels away. The rule of what is in reach is written in several places, and one copy is wrong.

## Findings

- Verified: `CraftingVenueRule.IsAvailable` passes `InteractionReach.TalkPx` (175, a distance) to its delegate. `CraftingStationProbe.HasNearbyNpc` names that parameter `radiusSquared` and passes its square root, about 13, to `HandRule.ReachesPoint`, which squares it again. Built stations are not affected.
- Verified: `StationSession.IsNearForgeStation` and `StationSession.GetRepairStationTier` hold the same search for a forge artisan twice.
- Verified: which repair station counts, and in which order (anvil, then workbench), is written in `CraftingVenueQuery.GetRepairStationTier` on the server and again in `StationSession.GetRepairStationTier`.
- Verified: `HandReachTableTests` asks the probe about built stations only, never about a person.

## Tasks

1. Repair the probe, with rows in `HandReachTableTests` for the smith and the shrine keeper just inside and just outside the reach.
2. Put the repair tier in one engine rule beside `CraftingVenueRule` that server and client both ask, and let the client's "near a forge" use the rule that already exists.
3. Leave one search for a person with a capability in `StationSession`.
4. Tests for the engine rule: anvil before workbench, the smith's own venue, none in reach, a wall between.

## Constraints

- `IsNearForgeStation` takes a wider distance for a window that is already open (`ForgeWindow.StayReach`): keep it.
- The probe asks with the interpolated position, `StationSession` with the predicted one and under the world gate. Keep each as it is.
- These questions are asked every frame: no closure and no allocation.
- At most seven constructor parameters, no partial file as a split, no interface with one implementer, no wrapper that only forwards, nothing kept for an older version. A split that makes the code harder to follow is left out, and the pull request says why.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `HandReachTableTests` finds the smith and the shrine keeper at 170 pixels and not at 180, and fails on the old probe.
- [ ] A search for `NpcCapabilities.ForgeArtisan` in `StationSession` finds one search loop.
- [ ] The order of repair stations stands in one method in `engine/`.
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

- Reach distances, tiers and prices.
- What the windows look like.
- Faults you find on the way: list them in the pull request, do not repair them.
