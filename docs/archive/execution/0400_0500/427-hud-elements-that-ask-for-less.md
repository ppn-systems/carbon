# 427 — HUD elements that ask for less

> **Type:** refactor
> **Scope:** `desktop/hud`
> **Depends on:** 426 (merged). Prompts 428 (`Carbon.Desktop.Rendering`) and 429 (`Carbon.Desktop`) may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/`
> - `desktop/Carbon.Desktop.Abstractions/World/Ports/`: a new narrow port, or a member moved to one
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/427-hud-elements-that-ask-for-less.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-111 D3 and D6 ask that a class of the client is handed what it uses. Prompts 423, 424 and 426 brought the windows there. What is left of `Carbon.Desktop.Hud` on `WideSessionPortAllowlist.txt` is the frame records and the elements over the world.

## Findings

- Reported by a text scan of the branch of 426: 36 files are left. None uses more than four members; about 17 only pass the read model on.
- Verified: most of those 17 name it because `HudElementView`, `HudElementPasses` and `ITopBanner` carry it in their signatures.
- Verified: `HudFrame`, `HudStep`, `HudWindowFrame`, `CardSurface` and `MapSources` hold it as a member named `World`.
- Verified by the review of PR #954: every feature port of `MultiplayerSession` is one object for the life of the session, and its views are the session itself.
- Reported by the review of PR #957: `WindowWorldChangeTests` has no case for the crafting tab, although `CraftPlanner` keeps an answer by the revision of the bag and the gold; and `HudModalPriorityTests` declares a `session` it no longer uses.

## Tasks

0. Write the case of the crafting tab in `WindowWorldChangeTests`, see it fail with a planted fault, and remove the unused `session`. If the case fails on the code as it is, open a blocker issue.
1. Hand each element the ports it reads when it is built, or with the call where it has no owner that could. Then take the read model out of `HudElementView`, `HudElementPasses` and `ITopBanner`.
2. Take it out of the frame records, once nothing reads it through them.
3. Do the same for the chat, the map and `TownFlight`. What composes the HUD and hands ports out may keep it; name it apart in `WideSessionPortTests` with its reason.
4. Rename the parameters and fields of the HUD that are called `world` or `session` and hold a narrow port, after what they answer.

## Constraints

- What a player sees stays the same: no pixel, order of drawing, order of clicks, text or timing changes. No golden image is written again.
- The plausible wrong result: an element that keeps an answer from an earlier world or character. Hold the port, never the answer; a banner that compares with the last frame starts afresh where it did before.
- Another: an element built before the session exists, or kept when the session is replaced. Show in the pull request when each is built.
- Another: a frame record that gathers the ports again. At most seven parameters.
- The frame allocates nothing new.
- No test loses an assertion, and no stand-in proves less than before.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No file of `Carbon.Desktop.Hud` stands on `WideSessionPortAllowlist.txt`, or the pull request gives the reason for each that does.
- [ ] No parameter or field of the HUD is called `world` or `session` while it holds a narrow port.
- [ ] The allocation tests of the frame pass with their budgets unchanged.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop.Rendering` and `Carbon.Desktop`: prompts of their own.
- The members of `IWorldReadModel` and `IGameplayController` themselves: a later prompt.
- Faults you find on the way: list them in the pull request, do not repair them.
