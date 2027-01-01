# 436 — The game out of the executable

> **Type:** refactor
> **Scope:** `app`, `desktop`
> **Depends on:** 434 (merged), ADR-221 D1, D2, D4. It runs alone in the client
> **Declared paths:**
> - `app/`, `desktop/`
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`, `tests/Directory.Build.props`, `*.slnx`, `tests/*.slnx`
> - `tests/server/`, `tools/`, `script/`, `.github/`: only names, paths and references the move forces
> - `AGENTS.md`, `ARCHITECTURE.md`, `CONTRIBUTING.md`, `.claude/skills/`, `docs/` except `docs/adr/` and `docs/archive/`, `resources/**/README.md`: only names and paths
> - `docs/execution/436-the-game-out-of-the-executable.md`, `docs/archive/execution/0400_0500/`

## Context

After prompt 434 the client's libraries stand in `app/`, but the scenes, menus, gameplay and input still live in the executable `Carbon.Desktop`, where no other machine could use them. ADR-221 gives them a library, `Carbon.App`, and leaves `desktop/` only what belongs to the PC.

## Findings

- Verified on the branch of 434: the executable holds about 320 source files: `Scenes/`, `Menu/`, `Gameplay/`, `Input/`, `Diagnostics/`, `CaptureHooks/`, and at its root `Program`, `DesktopApplication` and `WindowPreferenceBinding`.
- Verified: of these only a few touch the PC: `Program` and `ParentConsole`, `WindowsFailureBox` (Windows calls), `StartFailure`, `ConsoleLog` (takes the console), `LogFolder`, `Menu/ModPacks/PackFolder` and `Menu/Browsing/Worlds/WorldFolder` (start a program to show a folder), and `DesktopApplication` (makes `GameWindow`, reads the icon and the sounds beside the executable, makes `LocalWorld`).
- Verified: `DesktopApplication` does two jobs: it opens the window and the local world, and it composes the game and drives its frames.
- Verified: in the libraries of `app/`, `LocalHost*` and `LocalWorld` start a process, `HostLandSettings`, `ResourcePathLocator` and `PlayerDataFolder` ask for folders of the PC, and a few of them ask for the operating system.
- Verified: `HotPathGuardTests`, `NumberWritingTests`, `WideSessionPortTests`, `LocalizationLiteralAllowlist.txt`, `AreaDependencyTests` and `LayerDependencyTests` name paths of the executable.

## Tasks

1. Divide `DesktopApplication` while it still stands in the executable. One part composes the game and answers load, update, render, resize, focus and close; it is handed an `IGameWindow`, the local world, the sounds' folder and a way to show a folder. The other makes those things for the PC and runs the window.
2. Make `app/Carbon.App` and move there everything the PC does not own, names with it (`Carbon.App.Scenes`, `Carbon.App.Menu` and so on). `Carbon.Desktop` keeps the process, the command line and environment, the console and the message box, the making of the window, its icon, opening folders, and the staging of files at build and publish.
3. Write the guard of D4 over all of `app/`: no windowing or input library and no `GameWindow`, no start of a process, no question about the operating system, no native call, no folder of the executable or of the system. What still breaks it in the older libraries goes on a list by file, with the reason. The list only shrinks, and nothing from `Carbon.App` stands on it.

## Constraints

- The player sees no difference: the same start, screens, frames, sounds, log lines, files, saved places of the window, exit codes and behaviour when the start fails.
- Order matters and no test may see it: what is made before the window, what is made at load, what is released at close and again in the `finally`, and the session that is made beside the window (`connecting`). List the order before and after in the pull request.
- The plausible wrong result: one interface with everything of the machine behind it, handed through the whole game. Each scene gets only the one thing it uses, as today.
- Another: a guard that loses files. A guard that read a folder of the executable reads the new one and, where files stay behind, both. Give the number of files each sees before and after.
- Another: the executable's settings lost in the move: what the build stages beside it, trimming and Native AOT warnings, `InternalsVisibleTo`, warnings switched off there. Do not carry a switched-off warning to the library unless its code needs it.
- No type becomes public that does not have to be: the executable may be named in `InternalsVisibleTo`.
- The executable, its name, the launcher `Carbon` and the installer stay as they are. No project for another machine is made.
- No test loses an assertion. The frame allocates nothing new.
- Every pushed commit builds `Carbon.slnx`. Put the move in a commit of its own, without changes of behaviour or shape.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `desktop/Carbon.Desktop` holds only files of the PC; the pull request names each and why it stays.
- [ ] The guard was seen to fail with a planted `Process.Start`, `OperatingSystem.IsWindows()` and `AppContext.BaseDirectory` in `Carbon.App`.
- [ ] A test starts the composed game on a window that is not the real one, draws a frame of the title and closes it.
- [ ] The screenshot tool draws the title and a world as before. If this environment cannot run it, the pull request says so.
- [ ] A release build of the executable holds the same files beside it as before; compare the lists.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/stale_doc_refs.py --instructions
tools/ci/verify.sh --merge-master
```

## Out of scope

- The entries on the list: the local world's process, the folders and the window's own project come with the next prompt.
- The OpenGL profile, touch, and any change to what a screen shows.
