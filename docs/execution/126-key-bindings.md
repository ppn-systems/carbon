# 126 — Every key can be changed, skill keys work from the start

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Keys are fixed in code and the skill bar has none by default.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

No ADR: no new dependency and no wire change.

Part 2, keys.
- Turn the static ControlBindings table into an instance loaded from defaults plus a [keybinds] section in settings.ini that stores only the changed ones.
- Covers movement, sprint, jump, attack, interact, harvest, door, drop, rest, chat, all window keys, build keys, hotbar 1-9 and the 9 skill slots. Escape cannot be rebound. Each action has one key, or one of 5 mouse buttons; arrow keys stay as a fixed second set for movement.
- Replace SkillKeybinds with the same table; do not read the old field.
- Default skill keys: choose only free keys after listing every use in desktop/. Suggested: Shift+1 to Shift+9 if a modifier can be supported cleanly, since most letters are taken.
- Controls page: click a row, press a key, Escape cancels, Delete clears. A conflict swaps the two bindings and shows both rows. Add 'Reset to defaults'.
- Every hint text that names a key ([Z], [R], [C] in the locale files) takes the name from the binding through a placeholder. Add a guard test that no locale value holds a fixed key in brackets.
- No allocation per frame when polling.

Stays out: gamepad.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Window modes (prompt 125), gamepad.
