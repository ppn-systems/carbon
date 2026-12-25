# 276 — The chat line has a caret

> **Type:** feat
> **Scope:** desktop, graphics
> **Depends on:** 259 (on master)
> **ADR:** none (ADR-111 keeps its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Chat/ChatDraft.cs`, `ChatInputLine.cs`, `ChatInputBox.cs`, `ChatTypingKeys.cs`, `ChatPanelState.cs`, `Autocomplete/CommandCompletion.cs`, `Autocomplete/ChatAutocompleteController.cs`, and new files beside them
> - `desktop/Carbon.Desktop.Ui/Controls/TextFieldBuffer.cs` (only a text rule it shares with the chat line)
> - `graphics/Carbon.Graphics.Windowing/Input/InputState.cs`, `.../Abstractions/IInputState.cs`, a new file beside them for the editing key
> - Caller edits only: every reader and test double of `BackspaceTyped`
> - `docs/art/hud-ui.md`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/graphics/**` (input only)

## Context

The chat line has no caret: `ChatDraft` can append and remove the last letter. The caret drawn is always at the end, and `ChatInputBox` shows the tail. `IInputState` tells typed letters and `BackspaceTyped` in the order they arrive; no other editing key is told that way.

Someone who sees a wrong letter at the start of a long line has to delete the whole line to mend it.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the chat line has a caret.** Left, Right, Home, End, Delete, Ctrl+Left, Ctrl+Right; Backspace and typing work at the caret. It moves by whole letters (grapheme), Ctrl by words between spaces. A held key repeats as Backspace does. The line's text and caret are one thing that keeps itself right: composing (NFC) in the middle leaves the caret after the letter just typed, and the length limit counts the whole line. History recall, opening with `/` and reopening a refused line put the caret at the end. Completion offers what fits the line up to the caret, replaces the whole word the caret is in, keeps the rest of the line, adds no second space, and puts the caret after the word and its space. The box shows the part of the line that holds the caret. No selection, no clipboard.
- **D2, editing keys arrive one way.** `BackspaceTyped` becomes one event for the editing keys, in order with the typed letters, that says which key and whether Ctrl is held; no second event, and for the chat line only the repeat of a held key is polled, as for Backspace today. Other text fields take Backspace from it and ignore the rest.
- **D3, it looks like a caret.** One art pixel wide, as tall as the letters, in the box's own accent; it blinks as today and stands still, lit, while keys are pressed. With Reduce Motion it does not blink.

## Tasks

1. Tests as a table, red first: each key × empty line, start, middle, end, a letter with marks, a surrogate pair, a full line, a completion in the middle of a command.
2. D2, then D1, then D3; each its own commit that deletes the old code.
3. Captures of the chat box: the caret in the middle of a short line, in the middle of a line longer than the box, at the end. Look at them at full size.
4. The keyboard rules in `docs/art/hud-ui.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation per frame while the line is open and unchanged. `graphics/` stays free of the game.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The table of task 1 was red and is green.
- [ ] `git grep -n BackspaceTyped -- desktop graphics tests` finds nothing.
- [ ] Vietnamese typed in the middle of a line composes as at its end, with a test for a tone mark that arrives as its own character.
- [ ] An allocation test over frames with the line open and unchanged reports zero.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A selection, the clipboard, a caret in other text fields and in the menus, completion of new kinds of values.
