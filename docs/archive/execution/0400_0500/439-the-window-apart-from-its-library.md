# 439 — The window apart from its library

> **Type:** refactor
> **Scope:** `graphics/Carbon.Graphics.Windowing`, a new project `graphics/Carbon.Graphics.Windowing.Silk`
> **Depends on:** 436 (merged), ADR-221. Prompts 437 (`server/`) and 440 (the local world) may run beside this one
> **Declared paths:**
> - `graphics/Carbon.Graphics.Windowing/`, `graphics/Carbon.Graphics.Windowing.Silk/`, `graphics/*.slnx`
> - `tests/graphics/`, `tests/architecture/Carbon.Architecture.Tests/`, `tests/Directory.Build.props`, `*.slnx`, `tests/*.slnx`
> - `desktop/Carbon.Desktop/`, `app/`, `tests/desktop/`, `tools/`, `.github/`: only references, `using` lines, names and paths that the split forces
> - `AGENTS.md`, `ARCHITECTURE.md`, `.claude/skills/`, `docs/` except `docs/adr/` and `docs/archive/`: only names and paths
> - `docs/execution/439-the-window-apart-from-its-library.md`, `docs/archive/execution/0400_0500/`

## Context

The game in `app/` draws on an `IGameWindow` and names no windowing library (ADR-221 D4). But the interface stands in one project with its implementation, so every library of `app/` still brings Silk.NET's windowing, input and GLFW with it. ADR-221 D5 divides the two.

## Findings

- Verified: `Carbon.Graphics.Windowing` references the packages `Silk.NET.Windowing` and `Silk.NET.Input`. Six files name them: `InputState`, `DisplayModePlan`, `DisplayModeRules`, `GameWindow`, `WindowIcon`, `WindowPlacement`; `Win32WindowIcon` calls Windows.
- Verified: outside the project only `desktop/Carbon.Desktop/DesktopApplication.cs` and `tools/screenshots/Carbon.ScreenshotTool/ArtShowcaseRunner.cs` name `GameWindow`.
- Verified: `GameWindow` registers GLFW's window and input by hand, because Native AOT trims what is found by reflection.

## Tasks

1. Make `Carbon.Graphics.Windowing.Silk` and move there what names the library or calls the system. `Carbon.Graphics.Windowing` keeps the interface, the settings, the snapshots, the keys and buttons and `InputBuffer`, and references no package.
2. Only projects of a machine reference the new project: the executable, the tools that open a window and its tests. Write the guard: no project of `app/`, and no other library of `graphics/`, reaches it, directly or through another.
3. Give the tests of each half to the project they test.

## Constraints

- The player sees no difference: the same window, icon, display modes, saved places, frame rate limits, keys, Vietnamese typing, clipboard and order of events.
- The plausible wrong result: a Native AOT build without a window, because the registration of GLFW was trimmed or no longer runs. Publish the executable and start it under `xvfb`.
- Another: inside the namespace `Carbon.Graphics.Windowing` the word `Silk` now means our namespace, not the library's. Use `using` lines at the head of the file, not qualified names.
- No type becomes public that does not have to be. No test loses an assertion. The frame allocates nothing new.
- Guards that read the old folder read both; give the number of files each sees before and after.
- Every pushed commit builds `Carbon.slnx`. The move is a commit of its own.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `Carbon.Graphics.Windowing` has no package reference, and the output folder of the tests of `Carbon.App`'s libraries shows which projects still bring GLFW and why.
- [ ] The guard was seen to fail with a planted reference from `app/Carbon.App`.
- [ ] The published Native AOT executable opened a window and drew the title here, or the pull request says why it could not.
- [ ] A release build of the executable holds the same files beside it as before but for the new library.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The OpenGL profile and the headers of shaders (ADR-221 D6), which the next prompt takes.
- Audio, and any other package of `graphics/`.
