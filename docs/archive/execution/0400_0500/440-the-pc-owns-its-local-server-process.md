# 440 — The PC owns its local server process

> **Type:** refactor
> **Scope:** `app/Carbon.App.Networking/Singleplayer`, `desktop/Carbon.Desktop`
> **Depends on:** 436 (merged), ADR-221. Prompts 437 (`server/`) and 439 (the window) may run beside this one
> **Declared paths:**
> - `app/Carbon.App.Networking/`, `app/Carbon.App.Abstractions/Singleplayer/`, `app/Carbon.App.Abstractions/Configuration/Launch/`, `app/Carbon.App/`
> - `desktop/Carbon.Desktop/`
> - `tests/desktop/`, `tests/server/Carbon.Host.Tests/`, `tests/architecture/Carbon.Architecture.Tests/`, `tests/*.slnx`, `*.slnx`, `tests/Directory.Build.props`
> - `tools/`, `script/`, `.github/`: only names, paths and references the move forces
> - `AGENTS.md`, `ARCHITECTURE.md`, `.claude/skills/`, `docs/` except `docs/adr/` and `docs/archive/`: only names and paths
> - `docs/execution/440-the-pc-owns-its-local-server-process.md`, `docs/archive/execution/0400_0500/`

## Context

A local world is a server that the PC starts as a program of its own. On a phone the same world will run inside the app (ADR-221 D8). The game already asks an `ILocalWorld` and does not know which it is, but the code that starts the process still stands in `app/`, where ADR-221 D4 allows no process, no question about the operating system and no folder of the executable.

## Findings

- Verified: the list of `AppNamesNoMachineTests` holds four files of `app/Carbon.App.Networking/Singleplayer` for this: `HostLandSettings`, `LocalHostLaunchOptions`, `LocalHostLocator`, `LocalWorld`.
- Verified: `LocalHostRun`, `LocalHostShutdown` and `LocalHostReadinessProbe` serve the same process and are not on the list, for they only hold a `Process` and its streams.
- Verified: `LanAddressBook`, `LanDoorView` and `Discovery/` belong to the local network and not to the process.
- Verified: `PathOptions.HostBinaryPath` is read by these files only.

## Tasks

1. Move what starts, watches, steers and stops the process, and what looks for its program and its config, to `desktop/Carbon.Desktop/LocalWorlds`. What a world inside the app would use as well stays in `app/`; say for each file which it is.
2. Name the classes for what they are on the PC: the implementation of `ILocalWorld` is the local world as a process. No alias of an old name stays.
3. Without a local world the app offers none (ADR-221 D4). `ComposedGame` takes an `ILocalWorld?`; where it is missing, the title shows no way to singleplayer, and nothing asks for the land of a world. The PC always hands one in.
4. Take the four files off the guard's list, and add `Process` itself to what the guard finds, so that holding one counts too. Let it see through an alias as well (`using P = System.Diagnostics.Process;`), which the review of 436 found it does not.
5. `ComposedGameTests` checks after the close only that the director is gone. Let it also fail when the menu flow, the sprite batch or the audio is not released.

## Constraints

- On the PC nothing changes: the same program is found in the same order of places, with the same arguments, variables, secret, ports, tries, launch log, time limits, backup after a clean stop, and the same lines on the error stream.
- The variables and arguments are a contract with `Carbon.Host`, and another prompt renames types there. Change none of their text.
- The plausible wrong result: the folder searched from is no longer the executable's, so that a release finds no server and only a build in the repository does. Start a world from a published folder outside the repository.
- Another: a stop that is no longer awaited at the end, so that the world is lost. The order at close stays: the local world, then the session.
- Task 3 is for a machine without a server, not for a server that fails to start; that keeps its message. Test the title and the singleplayer screen without a local world.
- Tests of `Carbon.Host.Tests` that name these types move to the desktop tests if they can no longer see them. None is lost and none loses an assertion; give the numbers before and after.
- No type becomes public that does not have to be.
- Every pushed commit builds `Carbon.slnx`. The move is a commit of its own.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The list of the guard holds only `PlayerDataFolder` and `ResourcePathLocator`.
- [ ] A published game, in a folder outside the repository, started its server, entered a world or was seen ready, and stopped it with the world saved.
- [ ] The composed game on a handed window without a local world draws the title, and a test shows that it offers no singleplayer.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A server inside the app, which comes with the first phone.
- The player's folder and the folder of the resources: the next prompt hands those in.
