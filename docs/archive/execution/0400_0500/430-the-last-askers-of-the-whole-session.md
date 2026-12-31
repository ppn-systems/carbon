# 430 — The last askers of the whole session

> **Type:** refactor
> **Scope:** `desktop`
> **Depends on:** 427, 428 and 429 (merged)
> **Declared paths:**
> - `desktop/Carbon.Desktop/`
> - `desktop/Carbon.Desktop.Abstractions/World/`, `desktop/Carbon.Desktop.Abstractions/Session/`
> - `desktop/Carbon.Desktop.Hud/`: the methods that the listed files call, and `ToastsElement`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/`, `desktop/Carbon.Desktop.Rendering/Overlays/Nameplates/`: task 4 only
> - `desktop/Carbon.Desktop.Networking/Session/`: only the interfaces that `MultiplayerSession` implements
> - `tools/screenshots/`: the implementer of `ICaptureSession`
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/430-the-last-askers-of-the-whole-session.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-111 D3 and D6 ask that a class of the client is handed what it uses. Prompts 423 to 429 brought `WideSessionPortAllowlist.txt` from 227 files to 10. This prompt ends the list, so that the guard needs only the files that compose and hand ports out.

## Findings

- Verified on `master` after 427: the list holds `ItemUseRules`, `ICaptureSession`, `GameplayHotkeyRouter`, `ChatInput`, `Striking`, `WindowKeyboard`, `MenuFlow`, `HeroFollow`, `SceneSound` and `WorldPicture`.
- Verified: most read one to four members themselves: `WindowKeyboard` asks only for `Death`, `HeroFollow` for the terrain. `ItemUseRules.Refusal` is what holds `Striking`; `WorldSoundProbe.Read` is what holds `SceneSound`.
- Verified: outside itself `MenuFlow.Session` is read in five places: `DesktopApplication`, `ModsScene`, `StartScene`, `WorldLoadingScene` and `WorldGameplayScene`. Only the last composes a world from it.
- Reported by the review of PR #959: `InteractionAsks` (seven ports) and `InteractionSight` (four) carry ports that have nothing to do with each other; `WorldSoundProbe.Read` still takes the session and reads about ten members.
- Reported by the review of PR #960: `ToastsElement` reads one port from its constructor and the same port again with each call of `Age`; the comment at line 59 of `CoveredScreenTests` is out of date.
- Reported by the executor of 427: `GameplayHotkeyRouter`, `WindowKeyboard` and `HeroFollow` stay listed because methods of `HudInput` and `HudMap` they call ask for a wide port.
- Reported by the review of PR #958: `FiguresPainter` and `NameplateLayout` keep ports in fields between calls, and `FiguresPainter` holds `null!` until `Bind`; prompts 333 and 338 under `docs/` name `Atmospherics/BiomeParticleField.cs`, which moved to `World/Weathering`.

## Tasks

1. Hand the ten files the ports they use, beginning with `ItemUseRules` and `WorldSoundProbe.Read`. Give each its commit, or a few that belong together one.
2. `MenuFlow` and `ICaptureSession`: hand the scenes that read a part that part. If one place must still hand on the session, because a scene composes the world from it, it is named apart in `WideSessionPortTests` with that reason, and no other.
3. Split `InteractionAsks` and `InteractionSight` by the question their readers ask, or hand the ports to the class that asks where that leaves at most seven parameters.
4. Pass the views to `FiguresPainter` and `NameplateLayout` with the call instead of keeping them. Give `ToastsElement` its ports once, when it is built, and correct the comment in `CoveredScreenTests`.
5. Remove from `IWorldReadModel`, `IGameplayController` and `IWorldSession` the members that no code reads through any interface. An interface that is named only as a base of `IWorldSession` goes, if its members stay reachable there. State the number of members before and after.
6. When the list is empty, remove the file and the code that reads it, so that a new file can only pass by being named with a reason. Correct what ADR-111 says about the list, if it names it, and the moved path in the two prompts.

## Constraints

- What a player sees, hears and sends stays the same: no order of keys, clicks, sounds or packets, no text and no picture changes.
- The plausible wrong result: a file named by right to end the list. Only a class that builds others and hands them ports is named; the review checks each entry.
- Another: two views side by side of which a call swaps the order. Both are the session, so nothing fails; name the arguments where two of one type meet.
- Another: a member removed because no one names it on the interface, while a test, a tool or a mod reads it. Search `tools/`, `tests/` and `examples/` too.
- Sign-in, remembered accounts and passwords: names and types of parameters may change, nothing else.
- The frame allocates nothing new. At most seven constructor parameters.
- No test loses an assertion, and no stand-in proves less than before.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `WideSessionPortAllowlist.txt` is gone, or the pull request gives the reason for each file left.
- [ ] Each file named by right composes and hands ports out; the pull request lists those added here.
- [ ] The guard was seen to fail with a planted class that takes `IWorldReadModel`.
- [ ] The pull request states the members of the three interfaces before and after.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The scenes and pages that take the whole `MenuFlow` to open other screens.
- Faults you find on the way: list them in the pull request, do not repair them.
