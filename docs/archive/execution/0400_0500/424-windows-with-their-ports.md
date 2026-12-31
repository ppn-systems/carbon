# 424 — Build each window of the HUD with its ports

> **Type:** refactor
> **Scope:** `desktop/hud`
> **Depends on:** 423 (merged). Prompt 422 may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/`
> - `desktop/Carbon.Desktop.Abstractions/World/`, `desktop/Carbon.Desktop.Abstractions/Session/`
> - `desktop/Carbon.Desktop.Networking/Session/`: only the interfaces that `MultiplayerSession` implements
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`: only what it hands to the HUD
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/424-windows-with-their-ports.md`, `docs/archive/execution/0400_0500/`

## Scope as delivered

Narrowed by the decision on issue #953. This prompt delivered the test of a change of world and character (task 1), and task 2 for the windows that get their ports when built: the storage windows, the station windows except the forge, the menu windows except the codex, the player window with its bag, skills and character tabs, and the world map. The context, findings and tasks below are the prompt as it was written.

Left to prompt 426: the forge, codex and crafting with their widgets, then taking the session out of the methods of `HudWindow`, `HudPlayerTab`, `HudServerWindow` and `HudWindowRegistry`, and `StationScreenSwitcher`.

Left to prompt 427: the frames, `HitPlate`, `ITopBanner` and the elements, the renames that are left, and the members nobody reads through the large interfaces any more.

`Composition/HudWindows.cs` names the session by right: it hands out the ports.

## Context

Prompt 423 gave the widgets, painters and helpers of the HUD narrow ports and put a guard on the rest. The windows and the frames still pass `IWorldSession` and `IWorldReadModel` around, so 89 files of the HUD stay on `WideSessionPortAllowlist.txt`. Issue #949 lists them.

## Findings

- Verified: `HudWindow` hands `IWorldSession` to every window through about ten virtual methods, and `HudPlayerTab` does so for the tabs.
- Verified: `HudWindows` builds every window once, in the order they are drawn in, and has no session. `HudOverlayRenderer` is built without one in `WorldGameplayScene` and in about 42 places of the tests.
- Verified: `WorldGameplayScene` keeps its session in a readonly field, so the session lives at least as long as the HUD.
- Verified: `HudFrame`, `HudStep`, `HudWindowFrame`, `CodexFrame` and `ForgeContext` carry `IWorldReadModel` as `World`. A class reads `frame.World.Codex` without naming the interface, and the guard does not see it.
- Reported by the executor of 423: no window needs more than five ports; `WaystoneWindow` calls `IGameplayController.RequestPortalInteractAsync`, which no narrow port offers; several tests replace a port of the stand-in after the HUD is built.
- Reported by the review of PR #950: 135 parameters typed with a narrow port are still called `world` (123) or `session` (12), for example in `InventoryModalWidget` and `ChestGestures`; `PlayerWindow.HandleInput` hands `session.Storage` over each frame, so `RecordingWorldSession` no longer fails when the bag reads the chest, only when it calls it.
- Suspected: some ports are properties of the session that give another object after a world change or a new character. Check each one that a window is to hold.

## Tasks

1. Write the test that changes world and character with a window of each kind open (bag, chest, auction, trade, codex, forge, map), checks what each shows and sends afterwards, and passes on the old code. Commit it first.
2. Give the windows and tabs their ports when they are built, take the session out of the methods of `HudWindow` and `HudPlayerTab`, and bring the windows over one folder per commit. State in the first of these commits how a window gets its ports.
3. Take the read model out of the frames: a frame carries what belongs to this frame, and a class gets its port as the windows do.
4. Bring over what is left on the list for the HUD: `HudElementView.HitPlate`, `ICodexPage`, `ITopBanner`, `IWorldMapOpener` and the helpers that keep the world in a field.
5. Name each parameter and field of the HUD that holds a narrow port after what it answers (`inventory`, `economy`), not `world` or `session`. Let the stand-in of the chest prove again what it proved before 423, now that the window holds its ports.
6. Take a member out of `IWorldReadModel` or `IGameplayController` when nobody reads it through them any more, and lower the counts in `MultiplayerSessionPartsTests`.

## Constraints

- What a player sees, hears and sends stays the same: no pixel, text, order of packets, focus order or key changes. No golden image is written again.
- The plausible wrong result: a window that keeps an object of an earlier world or character. Where the session can replace a port, the window holds what answers for it at each call, never the replaced object.
- Another: an interface or a class that gathers the ports again, or a frame that carries them. At most seven constructor parameters.
- No window is built, opened or drawn in another order.
- The frame allocates nothing new: no closure, no boxed value, no list made per frame.
- The areas of the HUD stay without pairs (ADR-216). No rule moves into the HUD, and `ServerAuthorityTests` is not loosened.
- A test keeps what it proves. A test that replaced a port after the HUD was built sets it before; it does not lose an assertion.
- Every pushed commit builds `Carbon.slnx`: a commit script stops when the build fails.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [x] The test of task 1 stands in a commit before the change and passes at the head.
- [x] The pull request states the files on the list and the members of the large interfaces before and after.
- [x] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop.Rendering` and `Carbon.Desktop`: they stay on the list for a prompt of their own.
- Faults you find on the way: list them in the pull request, do not repair them.
