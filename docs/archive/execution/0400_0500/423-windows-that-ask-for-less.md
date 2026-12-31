# 423 — Hand each window of the HUD what it reads

> **Type:** refactor
> **Scope:** `desktop/hud`
> **Depends on:** 417 (merged). Prompts 421 and 422 run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/`
> - `desktop/Carbon.Desktop.Abstractions/World/`, `desktop/Carbon.Desktop.Abstractions/Session/`
> - `desktop/Carbon.Desktop.Networking/Session/`: only the interfaces that `MultiplayerSession` implements
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/423-windows-that-ask-for-less.md`, `docs/archive/execution/0400_0500/`

## Scope as delivered

Narrowed by the decision on issue #949. This prompt delivered the guard, and narrow ports for the widgets, painters and gesture helpers of the HUD whose parameters could be split. The context, findings and tasks below are the prompt as it was written.

Left to prompt 424: the test that changes world and character with a window of each kind open, the windows and player tabs, the frames that carry the read model, the shared interfaces (`HitPlate`, `ICodexPage`, `ITopBanner`, `IWorldMapOpener`), the helpers that keep the world or session in a field, and taking members out of the large interfaces.

## Context

ADR-111 D3 and D6 ask that a class of the client is handed what it uses, never an interface that gathers everything. `IWorldSession` and `IWorldReadModel` are such interfaces, and most of the HUD takes one of them. So nothing tells which window depends on what, a test of one window needs a stand-in of the whole session, and a new feature touches all of them.

## Findings

- Verified by a text scan: `IWorldSession` is named in 57 files of the HUD and `IWorldReadModel` in 151. Of the 57, 40 use one to three members; of the 151, 98 do.
- Verified: `IWorldReadModel` gathers nine views (`IWorldTerrainView`, `IWorldCombatView`, `IWorldInventoryView`, `IWorldEconomyView`, `IWorldConstructionView` and four small ones) and eight features (`Quests`, `Pets`, `Codex` and others). The large views hold features too: `IWorldTerrainView` has `Fishing`, `Farming`, `Treasure`, `Defence`, `Lightning` and `WorldBoss` beside the ground.
- Verified: `HudWindow` in `Common/Frames` hands `IWorldSession` to every window in about ten virtual methods (`Sync`, `HandleInput`, `HandlePointer`, `HandleWheel`, `CollectFocus`, `StaysOpen` and others), so each window sees all of it whatever it needs.
- Verified: `MultiplayerSessionPartsTests` counts the members of `IGameplayController` (23) and `IWorldReadModel` (89) and lets them only shrink.
- Suspected: the session lives as long as the HUD, so a window can be given its ports when it is built and the parameter can go from the methods of `HudWindow`. Check who builds the windows, and when, before you choose this.
- Suspected: a few small ports cover most of the rest, for example where the hero stands and whether the world is ready, the purse, what the bag holds.

## Tasks

1. Add a guard with a list of the files of `desktop/` that name `IWorldSession`, `IWorldReadModel` or `IGameplayController`. The list only shrinks, a stale entry fails, and the composition that hands out the ports is named apart with its reason.
2. State in one commit message how a window gets its ports, change `HudWindow` that way, then bring the windows and widgets over, one folder per commit, and shorten the list in the same commit.
3. Take a port that exists; make a new one only for what several classes ask together, and name it after what it answers. Take members out of the large interfaces when nobody reads them through these any more, and lower the counts in `MultiplayerSessionPartsTests`.

## Constraints

- What a player sees, hears and sends stays the same: no pixel, text, order of packets, focus order or key changes. No golden image is written again.
- The plausible wrong result: a window that keeps a value of an earlier world or character, because it was handed the value and not the port that answers. Hand over what is asked each time, never a figure or a catalog that can be replaced. Write a test that changes world and character with a window of each kind open, and see it pass on the old code first.
- Another: a constructor with nine ports, or a new interface that gathers ports again (`IHudPorts`). At most seven parameters; a window that needs more has more than one job, so split it.
- The frame allocates nothing new: no closure, no boxed value, no list made per frame.
- The client shows and asks, the server decides: no rule moves into the HUD, and `ServerAuthorityTests` is not loosened.
- The areas of the HUD stay without pairs (ADR-216).
- A test keeps what it proves; its stand-in may get smaller. No assertion is weakened.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [x] The widgets, painters and gesture helpers named above take the narrow ports they read. What still names one of the three interfaces stays in the guard's list, for prompt 424.
- [x] The guard fails on a new file that names one of them and on a stale entry.
- [x] The pull request states the number of files and the members of the large interfaces before and after.
- [ ] Every pushed commit builds `Carbon.slnx`. Not met for four commits; accepted, since the pull request is squashed.
- [x] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop.Rendering` (60 files) and `Carbon.Desktop` (82 files): they stay in the list for a prompt of their own.
- Faults you find on the way: list them in the pull request, do not repair them.
