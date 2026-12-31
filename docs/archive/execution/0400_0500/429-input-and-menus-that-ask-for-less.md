# 429 — Input and menus that ask for less

> **Type:** refactor
> **Scope:** `desktop`
> **Depends on:** 425 (merged). Prompts 426 (the HUD) and 428 (`Carbon.Desktop.Rendering`) may run beside this one; whoever comes second merges `master`
> **Declared paths:**
> - `desktop/Carbon.Desktop/`
> - `desktop/Carbon.Desktop.Abstractions/World/Ports/`, `desktop/Carbon.Desktop.Abstractions/Session/`: a new narrow port, or a member moved to one
> - `desktop/Carbon.Desktop.Networking/Session/`: only the interfaces that `MultiplayerSession` implements
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tools/`: only `using` lines, names and calls that a change forces
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/429-input-and-menus-that-ask-for-less.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-111 D3 and D6 ask that a class of the client is handed what it uses. About 80 files of `Carbon.Desktop` still take `IWorldSession`, `IWorldReadModel` or `IGameplayController` and stand on `WideSessionPortAllowlist.txt`. A new key, press or interaction touches them, and testing one needs a stand-in of the whole session.

## Findings

- Reported by a text scan: about 34 of them stand under `Gameplay/Input`, and most use one to four members. `WorldSoundProbe` uses 32, `InteractionController` 13, `RestPromptBuilder` 12, `WorldGameplayScene` 10.
- Verified by the review of PR #954: every feature port of `MultiplayerSession` is one object for the life of the session, and its views are the session itself.
- Verified: `IWorldSession` is made of smaller interfaces already: `IAuthenticationGateway`, `ICharacterRosterGateway`, `IGameConfigSource`, `IServerModAssetSource` and `ILinkPing` beside the read model and the commands.
- Reported by the review of PR #956: no test holds which button wins when two of `HudButtonPresses` and `SocialButtonPresses` would take one click, and about twenty scenes and pages take the whole `MenuFlow` and reach through it.

## Tasks

1. Write the test of the click order first: for the buttons of `HudButtonPresses` and `SocialButtonPresses`, which one takes a click that two would take. See it fail when two are swapped.
2. Hand the presses, interactions and helpers under `Gameplay/` the ports they use, one folder per commit, and shorten the list in the same commit. `WorldSoundProbe` holds several questions; split it by them.
3. Do the same for `Menu/` and `Scenes/`. What composes the scene and hands ports out may keep the session; name it apart in `WideSessionPortTests` with its reason.
4. Hand a scene or page the parts of `MenuFlow` it uses where that is at most four; those that open other screens keep the flow.

## Constraints

- What a player sees, hears and sends stays the same: no order of keys, clicks, prompts or packets, no sound and no text changes.
- The plausible wrong result: a press that is asked earlier or later than before, or a member read before the check that guarded it (`IsReady`, `Death`). Keep the moment of each read.
- Another: an interface that gathers the ports again. Take a port that exists; make a new one only for what several classes ask together. At most seven constructor parameters.
- Sign-in, remembered accounts and passwords: names and types of parameters may change, nothing else. No such value is kept longer or written anywhere new.
- The client sends intent and the server decides: `ServerAuthorityTests` is not loosened.
- The frame allocates nothing new.
- No test loses an assertion, and no stand-in proves less than before.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No file of `Carbon.Desktop` stands on `WideSessionPortAllowlist.txt`, or the pull request gives the reason for each that does.
- [ ] The test of the click order stands in a commit before the change and was seen to fail.
- [ ] The pull request states the files on the list before and after, and how many classes still take the whole `MenuFlow`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop.Hud` and `Carbon.Desktop.Rendering`: prompts of their own.
- Faults you find on the way: list them in the pull request, do not repair them.
