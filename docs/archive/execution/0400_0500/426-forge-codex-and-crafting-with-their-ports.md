# 426 — Forge, codex and crafting with their ports

> **Type:** refactor
> **Scope:** `desktop/hud`
> **Depends on:** 424 (merged). Prompt 425 may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/`
> - `desktop/Carbon.Desktop.Abstractions/World/Ports/`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`: only what it hands to the HUD
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/426-forge-codex-and-crafting-with-their-ports.md`, `docs/archive/execution/0400_0500/`

## Context

Prompt 424 gave most windows of the HUD their ports when they are built. Forge, codex and crafting still take the whole session with each call, so the parameter stays in every method of `HudWindow`, also for the windows that ignore it. Issue #953 lists what is left; the review of PR #954 lists what its tests do not hold.

## Findings

- Verified by the review of PR #954: every feature port of `MultiplayerSession` is one object for the life of the session, and its views are the session itself. A window that holds them answers for the world of the moment.
- Reported in #953: `ForgeWindow`, `CodexWindow` and `CraftingTab` are not converted because their widgets take `IWorldReadModel`: `ForgeAnvilModalWidget`, `ForgeContext` and the forge tabs; `CodexModalWidget`, `CodexFrame`, `ICodexPage` and the pages; `CraftingModalWidget`, `RecipeBrowser`, `RecipeRows`, `CraftPlanner`, `CraftingStationProbe`.
- Reported in #953: `StationScreenSwitcher` holds the session only for the forge and the crafting tab.
- Verified: in `RecordingWorldSession`, `Trading` used to throw without a world; now it gives a recorder, so a call to the trader before a world is set passes unseen.
- Reported by the review: `WindowWorldChangeTests` has no case for the trader (`TradeWindow`), its codex case sends nothing, and its bag case sends the same slot index for both characters.

## Tasks

1. Close the gaps of the tests first and see them pass before the change: the trader stand-in fails on a call without a world, and the cases of the trader, the codex and the bag each fail when the window keeps something of the first world. State the fault you planted for each.
2. Give the forge, the codex and the crafting tab their ports when they are built, one per commit with its widgets, pages and context, and shorten the list of `WideSessionPortTests` in the same commit.
3. Take the session out of the methods of `HudWindow`, `HudPlayerTab`, `HudServerWindow` and `HudWindowRegistry`, and out of `StationScreenSwitcher`.
4. Name the parameters and fields you touch after what they answer, not `world` or `session`.

## Constraints

- What a player sees, hears and sends stays the same: no pixel, text, order of packets, focus order or key changes. No golden image is written again.
- The plausible wrong result: a value or a catalog of an earlier world kept in a field. Hold the port and ask it each time.
- Another: a context record that carries the ports again. `CodexFrame` and `ForgeContext` carry what belongs to the frame; at most seven constructor parameters.
- The frame allocates nothing new: no closure, no boxed value, no list made per frame.
- The areas of the HUD stay without pairs (ADR-216, ADR-220). No test loses an assertion, and no stand-in proves less than before.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No method of a window or tab takes `IWorldSession` or `IWorldReadModel`.
- [ ] No file under `Codex/`, `Crafting/` or `Windows/` of the HUD stands on `WideSessionPortAllowlist.txt`, or the pull request gives the reason for each that does.
- [ ] Each case of `WindowWorldChangeTests` was seen to fail with a planted fault, named in the pull request.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `HudFrame`, `HudStep`, `HudWindowFrame`, the elements, `HitPlate` and `ITopBanner`: the next prompt.
- Faults you find on the way: list them in the pull request, do not repair them.
