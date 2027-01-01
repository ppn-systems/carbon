# 432 — Keys and buttons of our own

> **Type:** refactor
> **Scope:** `graphics`, `desktop`
> **Depends on:** none. Prompt 433 (`server/`) may run beside this one
> **Declared paths:**
> - `graphics/Carbon.Graphics.Windowing/`
> - `desktop/`: files that name `Silk.NET.Input`, and project files that no longer need a reference
> - `tests/graphics/`, `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`
> - `tools/screenshots/`: only `using` lines and calls that a changed type forces
> - `docs/execution/432-keys-and-buttons-of-our-own.md`, `docs/archive/execution/0400_0500/`

## Context

The screens, the HUD and the input of the client read the keyboard and the mouse through `IInputState`, but its snapshots speak in the `Key` and `MouseButton` of `Silk.NET.Input`. So everything that reads a key is tied to the windowing library of the PC. The interface should speak in types of this repository, and only the window should know where a press comes from.

## Findings

- Verified on `master` at `fe56e15de`: `KeyboardSnapshot` and `MouseSnapshot` take `Silk.NET.Input.Key` and `MouseButton` in their public methods, and each value of `EditingKey` is defined by a `Key` of Silk.
- Verified: 6 files of `Carbon.Desktop.Hud` and 26 of `Carbon.Desktop` import `Silk.NET.Input`, and about 20 files of the client's tests.
- Verified: `InputState` buffers keys by their number in arrays of fixed size, and holds the events of Silk's devices.
- Verified: `InputKey` and `InputButton` in `Carbon.Desktop.Abstractions` already repeat the library's names and values, because that project may not reference `graphics/`. Bindings are converted by value, and the player's settings file keeps them.
- Verified: `KeyCapture` goes through every value of `Key` with `Enum.GetValues`.

## Tasks

1. Add `Key` and `MouseButton` to `Carbon.Graphics.Windowing.Input`, with the names and numbers of the library's values. The snapshots, `EditingKey` and every reader use them.
2. Separate in `InputState` what is the game's from what is the library's. The buffering of a frame (latches, swallowed keys, editing keys, the Alt+Enter rule, scroll) becomes a type that is told of presses, moves, letters and scrolling in our own types and that a test can drive without a window. What listens to Silk's devices translates and tells it.
3. No file outside `graphics/Carbon.Graphics.Windowing/` names `Silk.NET.Input`. Add that rule to the architecture tests, for `graphics/`, `desktop/` and the tests of both.
4. Test that the numbers agree: each value of our `Key` and `MouseButton` with the library's of the same name and the reverse, and each value of `InputKey` and `InputButton` with ours.

## Constraints

- Every press, hold, release, repeat, typed letter and scroll reaches the game in the same frame as before, and the order of events within a frame stays.
- Saved bindings read as before: no number and no name in the settings file changes.
- The plausible wrong result: a value left out or numbered anew, so that one key does nothing. Task 4 must fail for a single wrong number; try it.
- Another: an alias with a value of its own. Where the library gives two names to one number, keep both and the order `Enum.GetValues` and `ToString` give, since `KeyCapture` and key names depend on it.
- Nothing is allocated per frame, and the translation is a cast, not a table.
- No new project and no new package. The split of the window from its implementation is a later prompt.
- No test loses an assertion.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep "Silk.NET.Input"` finds files only in `graphics/Carbon.Graphics.Windowing/`, in the tests that compare the numbers and in the rule itself.
- [ ] The rule was seen to fail with a planted import, and the comparison of numbers with a planted wrong number.
- [ ] The buffering of a frame is tested without a window: press, hold, release within one frame, repeat, Alt+Enter, an editing key with Ctrl, scroll.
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

- Touch, gamepads, and any project for another platform.
- Moving or renaming projects.
- Faults you find on the way: list them in the pull request, do not repair them.
